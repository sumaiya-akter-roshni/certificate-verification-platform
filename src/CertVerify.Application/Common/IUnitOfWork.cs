namespace CertVerify.Application.Common;

/// <summary>One database transaction for a use case that must save everything or nothing.</summary>
public interface IUnitOfWork
{
    Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}

/// <summary>Disposing without <see cref="CommitAsync"/> rolls everything back.</summary>
public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
