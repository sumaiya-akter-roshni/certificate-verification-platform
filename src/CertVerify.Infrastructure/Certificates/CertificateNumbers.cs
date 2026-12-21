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
                MERGE CertificateNumberCounters WITH (HOLDLOCK) AS counter
                USING (SELECT {(short)year} AS Year) AS wanted ON counter.Year = wanted.Year
                WHEN MATCHED THEN UPDATE SET LastValue = counter.LastValue + 1
                WHEN NOT MATCHED THEN INSERT (Year, LastValue) VALUES (wanted.Year, 1)
                OUTPUT inserted.LastValue AS Value;
                """)
            .ToListAsync(cancellationToken);

        return ICertificateNumbers.Format(year, value.Single());
    }
}
