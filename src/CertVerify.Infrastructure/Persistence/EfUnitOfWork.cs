using CertVerify.Application.Common;
using Microsoft.EntityFrameworkCore.Storage;

namespace CertVerify.Infrastructure.Persistence;

internal sealed class EfUnitOfWork(CertVerifyDbContext db) : IUnitOfWork
{
    public async Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        new EfTransaction(db, await db.Database.BeginTransactionAsync(cancellationToken));

    /// <summary>
    /// A rollback forgets the changes the context still holds too, so the next transaction in the same scope starts from
    /// the database and never saves what was rolled back.
    /// </summary>
    private sealed class EfTransaction(CertVerifyDbContext db, IDbContextTransaction transaction) : ITransaction
    {
        private bool _isCommitted;

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await transaction.CommitAsync(cancellationToken);
            _isCommitted = true;
        }

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            if (!_isCommitted)
            {
                db.ChangeTracker.Clear();
            }
        }
    }
}
