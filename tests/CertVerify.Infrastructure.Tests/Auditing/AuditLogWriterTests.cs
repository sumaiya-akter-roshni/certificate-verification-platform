using System.Net;
using System.Text.Json;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Institutions;
using CertVerify.Infrastructure.Auditing;
using CertVerify.Infrastructure.Persistence;
using CertVerify.Infrastructure.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Auditing;

[Collection(DatabaseCollection.Name)]
public class AuditLogWriterTests(DatabaseFixture database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Writes_user_ip_time_and_details()
    {
        await using var db = database.CreateContext();
        var user = await TestData.AddUserAsync(db);
        var entityId = Guid.NewGuid().ToString();
        var writer = Writer(db, user.Id, IPAddress.Parse("203.0.113.7"));

        await writer.WriteAsync(new AuditEntry(AuditActions.Approve, "Certificate", entityId, new { CertificateNo = "DEB-2025-0000001" }));

        await using var check = database.CreateContext();
        var row = await check.AuditLogs.SingleAsync(a => a.EntityId == entityId);
        Assert.Equal(user.Id, row.UserId);
        Assert.Equal(AuditActions.Approve, row.Action);
        Assert.Equal("Certificate", row.EntityType);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), row.IpAddress);
        Assert.Equal(Now, row.OccurredAt);
        Assert.Equal("DEB-2025-0000001", JsonDocument.Parse(row.Details!).RootElement.GetProperty("certificateNo").GetString());
    }

    [Fact]
    public async Task Failed_login_is_written_without_a_user()
    {
        await using var db = database.CreateContext();
        var entityId = Guid.NewGuid().ToString();

        await Writer(db, userId: null, ip: null).WriteAsync(new AuditEntry(AuditActions.LoginFailed, "User", entityId));

        await using var check = database.CreateContext();
        var row = await check.AuditLogs.SingleAsync(a => a.EntityId == entityId);
        Assert.Null(row.UserId);
        Assert.Null(row.Details);
    }

    [Fact]
    public async Task Pending_changes_are_saved_together_with_the_audit_row()
    {
        await using var db = database.CreateContext();
        var eiin = $"9{TestData.Next():D5}";
        db.Institutions.Add(new Institution { Id = Guid.NewGuid(), Eiin = eiin, Name = "Audit Test School", District = "Dhaka" });

        await Writer(db, userId: null, ip: null).WriteAsync(new AuditEntry(AuditActions.Create, "Institution", eiin));

        await using var check = database.CreateContext();
        Assert.True(await check.Institutions.AnyAsync(i => i.Eiin == eiin));
        Assert.True(await check.AuditLogs.AnyAsync(a => a.EntityId == eiin));
    }

    [Fact]
    public async Task A_broken_unique_index_becomes_UniqueConstraintException()
    {
        await using var db = database.CreateContext();
        var existing = SeedData.Exams[0];
        db.Exams.Add(new CertVerify.Domain.Exams.Exam { Id = Guid.NewGuid(), Type = existing.Type, Year = existing.Year, DisplayName = "Copy" });

        var error = await Assert.ThrowsAsync<UniqueConstraintException>(
            () => Writer(db, userId: null, ip: null).WriteAsync(new AuditEntry(AuditActions.Create, "Exam")));

        Assert.Equal("IX_Exams_Type_Year", error.ConstraintName);
    }

    [Fact]
    public async Task A_second_certificate_for_the_same_roll_is_reported_as_that_rule()
    {
        // The use cases know the rule, not the name of the index behind it.
        await using var db = database.CreateContext();
        var user = await TestData.AddUserAsync(db);
        var first = TestData.Draft(user.Id);
        db.Certificates.Add(first);
        await db.SaveChangesAsync();
        var second = TestData.Draft(user.Id);
        second.RollNo = first.RollNo;
        db.Certificates.Add(second);

        var error = await Assert.ThrowsAsync<UniqueConstraintException>(
            () => Writer(db, userId: null, ip: null).WriteAsync(new AuditEntry(AuditActions.Create, "Certificate")));

        Assert.Equal(UniqueRules.RollPerExam, error.ConstraintName);
    }

    [Fact]
    public async Task Many_entries_are_written_in_the_order_given_with_their_own_actor()
    {
        await using var db = database.CreateContext();
        var user = await TestData.AddUserAsync(db);
        var actor = await TestData.AddUserAsync(db);
        var ids = Enumerable.Range(0, 300).Select(_ => Guid.NewGuid().ToString()).ToList();
        var entries = ids.Select((id, n) => new AuditEntry(AuditActions.Create, "Certificate", id, new { RowNumber = n + 2 }, ActorId: actor.Id)).ToList();

        await Writer(db, user.Id, IPAddress.Parse("203.0.113.9")).WriteManyAsync(entries);

        await using var check = database.CreateContext();
        var rows = await check.AuditLogs.AsNoTracking().Where(a => ids.Contains(a.EntityId!)).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(ids, rows.Select(r => r.EntityId));
        Assert.All(rows, row => Assert.Equal((actor.Id, IPAddress.Parse("203.0.113.9"), Now), (row.UserId!.Value, row.IpAddress!, row.OccurredAt)));
        Assert.Equal(301, JsonDocument.Parse(rows[^1].Details!).RootElement.GetProperty("rowNumber").GetInt32());
    }

    [Theory]
    [InlineData("", "Certificate")]
    [InlineData("Approve", " ")]
    public async Task Action_and_entity_type_are_required(string action, string entityType)
    {
        await using var db = database.CreateContext();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => Writer(db, userId: null, ip: null).WriteAsync(new AuditEntry(action, entityType)));
    }

    private static AuditLogWriter Writer(CertVerifyDbContext db, Guid? userId, IPAddress? ip) =>
        new(db, new FixedUser(userId, ip), new FixedClock(Now));

    private sealed record FixedUser(Guid? UserId, IPAddress? IpAddress) : ICurrentUser;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
