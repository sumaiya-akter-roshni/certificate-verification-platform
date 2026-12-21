using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace CertVerify.Api.IntegrationTests.Database;

/// <summary>
/// NFR-REL-02: the real scripts from deploy/database, run on a real server. The restored database has another name on
/// the same server; the scripts never look at the old one.
/// </summary>
public sealed class BackupRestoreTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static int _counter;
    private readonly string _folder = $"/tmp/backups_{Interlocked.Increment(ref _counter)}";
    private readonly string _restored = $"restored_{_counter}";
    private MsSqlContainer _server = default!;

    public async Task InitializeAsync()
    {
        _server = await TestSqlServer.ContainerAsync();
        foreach (var script in Directory.GetFiles(ScriptFolder(), "*.sh"))
        {
            var text = (await File.ReadAllTextAsync(script)).ReplaceLineEndings("\n");
            await _server.CopyAsync(Encoding.UTF8.GetBytes(text), "/scripts/" + Path.GetFileName(script));
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Certificates_restored_into_a_new_database_still_verify_and_the_ledger_is_healthy()
    {
        var token = await IssueAsync("Student Backup");
        var superAdmin = (await api.SignedInAsync(StaffRoles.SuperAdmin)).Item1;
        var backup = await BackupAsync();

        var restore = await RestoreAsync(backup);

        Assert.True(restore.ExitCode == 0, restore.Stderr);
        Assert.Contains("The ledger chain has no gaps.", restore.Stdout);
        var user = await RunAsync($"DATABASE={_restored} APP_USER={_restored}_app APP_PASSWORD=Only-for-this-test-1 sh /scripts/app-user.sh");
        Assert.True(user.ExitCode == 0, user.Stderr);
        var application = new SqlConnectionStringBuilder(Restored()) { UserID = $"{_restored}_app", Password = "Only-for-this-test-1" };
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("ConnectionStrings:CertVerify", application.ConnectionString));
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
        Assert.Equal(0, (await RestoreAsync(await BackupAsync())).ExitCode);

        Assert.Equal(50003, await SqlErrorAsync("UPDATE Certificates SET StudentName = 'X' WHERE Status = 2"));
        Assert.Equal(37359, await SqlErrorAsync("DELETE FROM LedgerEntries"));

        async Task<int> SqlErrorAsync(string sql) =>
            (await Assert.ThrowsAsync<SqlException>(() => TestSqlServer.ExecuteAsync(Restored(), sql))).Number;
    }

    [Fact]
    public async Task A_changed_backup_file_is_refused()
    {
        var backup = await BackupAsync();
        await RunAsync($"printf x >> {_folder}/{backup}");

        var restore = await RestoreAsync(backup);

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("not the file that was saved", restore.Stderr);
        await Assert.ThrowsAsync<SqlException>(() => TestSqlServer.ExecuteAsync(Restored(), "SELECT 1"));
    }

    [Fact]
    public async Task An_existing_database_is_never_overwritten()
    {
        var backup = await BackupAsync();
        await TestSqlServer.ExecuteAsync(_server.GetConnectionString(), $"CREATE DATABASE {_restored}");
        await TestSqlServer.ExecuteAsync(Restored(), "CREATE TABLE keep_me (id int)");

        var restore = await RestoreAsync(backup);

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("already exists", restore.Stderr);
        await TestSqlServer.ExecuteAsync(Restored(), "SELECT * FROM keep_me");
    }

    [Fact]
    public async Task A_restored_ledger_with_a_missing_entry_gives_a_warning()
    {
        await using var changed = new ApiFactory();
        await changed.InitializeAsync();
        await IssueAsync("Student One", changed);
        await IssueAsync("Student Two", changed);
        await changed.TamperLedgerAsync(db => db.LedgerEntries.Where(e => e.Sequence == 1).ExecuteDeleteAsync());

        var restore = await RestoreAsync(await BackupAsync(changed));

        Assert.NotEqual(0, restore.ExitCode);
        Assert.Contains("do not fit the hash chain", restore.Stderr);
    }

    [Fact]
    public async Task Backups_older_than_30_days_are_deleted_and_newer_ones_and_other_files_stay()
    {
        await RunAsync($$"""
            mkdir -p {{_folder}} && cd {{_folder}}
            for age in 29 31; do for end in bak bak.sha256; do
                touch -d "@$(( $(date +%s) - age * 86400 ))" "certverify_$age.$end"
            done; done
            touch -d "@$(( $(date +%s) - 99 * 86400 ))" notes.txt
            """);

        var newest = await BackupAsync();

        Assert.Equal(new[] { "certverify_29.bak", "certverify_29.bak.sha256", newest, newest + ".sha256", "notes.txt" }.Order(), (await FilesAsync()).Order());
    }

    [Fact]
    public async Task A_failed_backup_says_so_and_deletes_nothing()
    {
        await RunAsync($"mkdir -p {_folder} && touch -d @0 {_folder}/certverify_old.bak");

        var backup = await RunAsync($"DATABASE=no_such_database BACKUP_DIR={_folder} sh /scripts/backup.sh");

        Assert.NotEqual(0, backup.ExitCode);
        Assert.Equal(["certverify_old.bak"], await FilesAsync());
    }

    [Fact]
    public async Task Only_the_owner_can_read_a_backup_and_the_server_keeps_no_copy()
    {
        var name = await BackupAsync();

        Assert.Equal("600", (await RunAsync($"stat -c %a {_folder}/{name}")).Stdout.Trim());
        Assert.DoesNotContain(name, (await RunAsync("ls /var/opt/mssql/backup")).Stdout);
    }

    private async Task<string> IssueAsync(string studentName, ApiFactory? factory = null)
    {
        factory ??= api;
        var (issuer, _) = await factory.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await factory.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(DraftData.Draft(studentName: studentName));
        (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).EnsureSuccessStatusCode();
        return await factory.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
    }

    /// <summary>Runs backup.sh and returns the name of the file it made.</summary>
    private async Task<string> BackupAsync(ApiFactory? factory = null)
    {
        var before = await FilesAsync();
        var backup = await RunAsync($"DATABASE={(factory ?? api).Database.Name} BACKUP_DIR={_folder} sh /scripts/backup.sh");
        Assert.True(backup.ExitCode == 0, backup.Stderr + backup.Stdout);
        return Assert.Single((await FilesAsync()).Except(before), f => f.EndsWith(".bak", StringComparison.Ordinal));
    }

    private Task<ExecResult> RestoreAsync(string file) => RunAsync($"sh /scripts/restore.sh {_folder}/{file} {_restored}");

    private async Task<string[]> FilesAsync() =>
        (await RunAsync($"ls {_folder} 2>/dev/null || true")).Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private string Restored() => new SqlConnectionStringBuilder(_server.GetConnectionString()) { InitialCatalog = _restored, ConnectTimeout = 5 }.ConnectionString;

    private Task<ExecResult> RunAsync(string command) =>
        _server.ExecAsync(["sh", "-c", "export SQLCMDSERVER=localhost SQLCMDUSER=sa SQLCMDPASSWORD=\"$MSSQL_SA_PASSWORD\"\n" + command.ReplaceLineEndings("\n")]);

    private static string ScriptFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "deploy", "database"));
}
