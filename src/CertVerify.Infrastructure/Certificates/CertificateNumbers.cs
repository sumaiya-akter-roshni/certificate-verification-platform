using CertVerify.Application.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class CertificateNumbers(CertVerifyDbContext db) : ICertificateNumbers
{
    public async Task<string> NextAsync(int year, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A certificate number must be taken inside a transaction.");
        }

        // One statement: creates the year's row or adds 1, and keeps the row locked until the transaction ends.
        // A rolled-back approval gives its number back, so there are no gaps.
        var value = await db.Database
            .SqlQuery<int>($"""
                INSERT INTO "CertificateNumberCounters" ("Year", "LastValue") VALUES ({(short)year}, 1)
                ON CONFLICT ("Year") DO UPDATE SET "LastValue" = "CertificateNumberCounters"."LastValue" + 1
                RETURNING "LastValue" AS "Value"
                """)
            .ToListAsync(cancellationToken);

        return ICertificateNumbers.Format(year, value.Single());
    }
}
