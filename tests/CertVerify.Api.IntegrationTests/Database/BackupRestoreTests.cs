using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CertVerify.Api.IntegrationTests.Database;

/// <summary>NFR-REL-02: the real scripts from deploy/database, run on real servers.</summary>
public sealed class BackupRestoreTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string Restored = "certverify_restored";
    private const string AllBackups = "ls /backups | grep dump$ || true";
    private readonly PostgreSqlContainer _newServer = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _newServer.StartAsync();
        await CopyScriptsAsync(api.Postgres);
        await CopyScriptsAsync(_newServer);
        await RunAsync(api.Postgres, "rm -rf /backups");
    }

    public Task DisposeAsync() => _newServer.DisposeAsync().AsTask();

    [Fact]
    public async Task Certificates_restored_on_an_empty_server_still_verify_and_the_ledger_is_healthy()
    {
        var token = await IssueAsync("Student Backup");
        var superAdmin = (await api.SignedInAsync(StaffRoles.SuperAdmin)).Item1;
        await MoveBackupToNewServerAsync(await BackupAsync());

        var restore = await RunAsync(_newServer, $"/scripts/restore.sh /backups/a.dump {Restored}");

        Assert.True(restore.ExitCode == 0, restore.Stderr);
        Assert.Contains("The ledger chain is complete.", restore.Stdout);
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("ConnectionStrings:CertVerify", ConnectionTo(Restored)));
        using var client = api.CreateHttpsClient(app);
        var verified = await client.GetFromJsonAsync<JsonElement>($"/api/v1/public/verify/{token}");
        Assert.Equal("Authentic", verified.GetProperty("result").GetString());
        Assert.Equal("Student Backup", verified.GetProperty("certificate").GetProperty("studentName").GetString());

        client.DefaultRequestHeaders.Authorization = superAdmin.DefaultRequestHeaders.Authorization;
        var check = await (await client.PostAsync("/api/v1/ledger/check", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", check.GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_restored_database_still_protects_issued_certificates_and_the_ledger()
    {
        await IssueAsync("Student Guard");
        await MoveBackupToNewServerAsync(await BackupAsync());
        Assert.Equal(0, (await RunAsync(_newServer, $"/scripts/restore.sh /backups/a.dump {Restored}")).ExitCode);

        await using var connection = new NpgsqlConnection(ConnectionTo(Restored));
        await connection.OpenAsync();

        Assert.Equal(PostgresErrorCodes.RaiseException, await SqlErrorAsync("""UPDATE "Certificates" SET "StudentName" = 'X' WHERE "Status" = 2"""));
        Assert.Equal(PostgresErrorCodes.RaiseException, await SqlErrorAsync("""DELETE FROM "LedgerEntries" """));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, await SqlErrorAsync("""SET ROLE certverify_app; DELETE FROM "LedgerEntries" """));

        async Task<string?> SqlErrorAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState;
        }
    }

    [Fact]
    public async Task A_changed_backup_file_is_refused()
    {
        await MoveBackupToNewServerAsync(await BackupAsync());
        await RunAsync(_newServer, "printf x >> /backups/a.dump");

        var restore = await RunAsync(_newServer, $"/scripts/restore.sh /backups/a.dump {Restored}");

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("not the file that was saved", restore.Stderr);
        Assert.DoesNotContain(Restored, (await RunAsync(_newServer, "psql -l")).Stdout);
    }

    [Fact]
    public async Task An_existing_database_is_never_overwritten()
    {
        await MoveBackupToNewServerAsync(await BackupAsync());
        await RunAsync(_newServer, $"createdb {Restored} && psql -d {Restored} -c 'CREATE TABLE keep_me (id int)'");

        var restore = await RunAsync(_newServer, $"/scripts/restore.sh /backups/a.dump {Restored}");

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("keep_me", (await RunAsync(_newServer, $"psql -d {Restored} -c '\\dt'")).Stdout);
    }

    [Fact]
    public async Task A_restored_ledger_that_was_changed_gives_a_warning()
    {
        await IssueAsync("Student Chain");
        await RunAsync(api.Postgres, "createdb -T template0 changed && pg_dump | psql -q -d changed");
        var tamper = await RunAsync(
            api.Postgres,
            """psql -v ON_ERROR_STOP=1 -d changed -c "SET session_replication_role = replica; UPDATE \"LedgerEntries\" SET \"PayloadHash\" = '\x00'" """);
        Assert.True(tamper.ExitCode == 0, tamper.Stderr);
        await MoveBackupToNewServerAsync(await BackupAsync("PGDATABASE=changed"));

        var restore = await RunAsync(_newServer, $"/scripts/restore.sh /backups/a.dump {Restored}");

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("do not fit the hash chain", restore.Stderr);
    }

    [Fact]
    public async Task Backups_older_than_30_days_are_deleted_and_newer_ones_and_other_files_stay()
    {
        await RunAsync(api.Postgres, """
            mkdir -p /backups && cd /backups
            for age in 29 31; do for end in dump dump.sha256; do
                touch -d "@$(( $(date +%s) - age * 86400 ))" "certverify_$age.$end"
            done; done
            touch -d "@$(( $(date +%s) - 99 * 86400 ))" notes.txt
            """);

        var newest = await BackupAsync();

        var files = (await RunAsync(api.Postgres, "ls /backups")).Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(new[] { "certverify_29.dump", "certverify_29.dump.sha256", newest, newest + ".sha256", "notes.txt" }.Order(), files.Order());
    }

    [Fact]
    public async Task A_failed_backup_says_so_and_deletes_nothing()
    {
        await RunAsync(api.Postgres, "mkdir -p /backups && touch -d @0 /backups/certverify_old.dump");

        var backup = await RunAsync(api.Postgres, "PGDATABASE=no_such_database /scripts/backup.sh");

        Assert.NotEqual(0, backup.ExitCode);
        Assert.Equal("certverify_old.dump", (await RunAsync(api.Postgres, "ls /backups")).Stdout.Trim());
    }

    [Fact]
    public async Task Only_the_owner_can_read_a_backup()
    {
        var name = await BackupAsync();

        Assert.Equal("600", (await RunAsync(api.Postgres, $"stat -c %a /backups/{name}")).Stdout.Trim());
    }

    private async Task<string> IssueAsync(string studentName)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(DraftData.Draft(studentName: studentName));
        (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).EnsureSuccessStatusCode();
        return await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
    }

    /// <summary>Runs backup.sh and returns the name of the file it made.</summary>
    private async Task<string> BackupAsync(string setting = "PGDATABASE=postgres")
    {
        var before = (await RunAsync(api.Postgres, AllBackups)).Stdout.Split('\n');
        var backup = await RunAsync(api.Postgres, $"{setting} /scripts/backup.sh");
        Assert.True(backup.ExitCode == 0, backup.Stderr);
        return Assert.Single((await RunAsync(api.Postgres, AllBackups)).Stdout.Split('\n').Except(before));
    }

    private async Task MoveBackupToNewServerAsync(string name)
    {
        await RunAsync(_newServer, "mkdir -p /backups");
        await _newServer.CopyAsync(await api.Postgres.ReadFileAsync($"/backups/{name}"), "/backups/a.dump");
        var checksum = (await RunAsync(api.Postgres, $"cat /backups/{name}.sha256")).Stdout.Replace(name, "a.dump", StringComparison.Ordinal);
        await _newServer.CopyAsync(Encoding.UTF8.GetBytes(checksum), "/backups/a.dump.sha256");
    }

    private string ConnectionTo(string database) =>
        new NpgsqlConnectionStringBuilder(_newServer.GetConnectionString()) { Database = database }.ConnectionString;

    private static Task<ExecResult> RunAsync(PostgreSqlContainer server, string command) =>
        server.ExecAsync(["sh", "-c", "export PGUSER=postgres\n" + command.ReplaceLineEndings("\n")]);

    private static async Task CopyScriptsAsync(PostgreSqlContainer server)
    {
        foreach (var script in Directory.GetFiles(ScriptFolder(), "*.sh"))
        {
            var text = (await File.ReadAllTextAsync(script)).ReplaceLineEndings("\n");
            await server.CopyAsync(Encoding.UTF8.GetBytes(text), "/scripts/" + Path.GetFileName(script), fileMode: UnixFileModes.UserRead | UnixFileModes.UserExecute);
        }
    }

    private static string ScriptFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "deploy", "database"));
}
