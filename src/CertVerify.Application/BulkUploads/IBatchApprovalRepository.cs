using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;

namespace CertVerify.Application.BulkUploads;

/// <summary>Writes of "approve all" (US-14). Each certificate is approved in its own transaction by <see cref="BatchApprovalStepHandler"/>.</summary>
public interface IBatchApprovalRepository
{
    /// <summary>The upload, locked until the transaction ends, so two Approvers never start one batch twice.</summary>
    Task<BulkUpload?> FindUploadForUpdateAsync(Guid uploadId, CancellationToken cancellationToken = default);

    /// <summary>True if an "approve all" of the upload is running.</summary>
    Task<bool> IsApprovingAsync(Guid uploadId, CancellationToken cancellationToken = default);

    /// <summary>The certificates of the upload waiting for approval, and how many of them <paramref name="userId"/> created.</summary>
    Task<(int Waiting, int Own)> CountWaitingAsync(Guid uploadId, Guid userId, CancellationToken cancellationToken = default);

    void Add(BatchApproval approval);

    /// <summary>The uploads with a running "approve all", oldest first.</summary>
    Task<IReadOnlyList<Guid>> ApprovingAsync(CancellationToken cancellationToken = default);

    /// <summary>The running "approve all" of the upload, locked until the transaction ends.</summary>
    Task<BatchApproval?> FindRunningForUpdateAsync(Guid uploadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The next certificate of the run's upload, by roll, that waits for approval, was sent before the run started and
    /// was not created by its Approver. One sent again after the start waits for the next run: the Approver did not see it.
    /// </summary>
    Task<Guid?> NextWaitingAsync(BatchApproval approval, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);
}

/// <summary>The approval of a whole file, and how far it is.</summary>
/// <param name="Id">The id of this approval.</param>
/// <param name="BulkUploadId">The id of the upload.</param>
/// <param name="Status">Whether it is still running.</param>
/// <param name="TotalRows">How many certificates it approves.</param>
/// <param name="ApprovedRows">How many are approved so far.</param>
/// <param name="SkippedRows">How many were left for another Approver, because this one created them.</param>
/// <param name="StartedAt">When it started.</param>
/// <param name="CompletedAt">When it ended. Null while it is running.</param>
/// <param name="ApproverId">The account that started it.</param>
/// <param name="Approver">The name of that person.</param>
public sealed record BatchApprovalSummary(
    Guid Id, Guid BulkUploadId, BatchApprovalStatus Status, int TotalRows, int ApprovedRows, int SkippedRows,
    DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, Guid ApproverId, string? Approver);

/// <summary>A file with certificates that wait for approval.</summary>
/// <param name="Id">The id of the upload.</param>
/// <param name="FileName">The name of the file.</param>
/// <param name="UploadedBy">The name of the person who uploaded it.</param>
/// <param name="UploadedAt">When it was uploaded.</param>
/// <param name="PendingRows">How many of its certificates wait for approval.</param>
/// <param name="OwnRows">How many of those you created, so you cannot approve them.</param>
/// <param name="Approval">The newest approval of the whole file. Null when there was none.</param>
public sealed record BatchSummary(
    Guid Id, string FileName, string? UploadedBy, DateTimeOffset UploadedAt, int PendingRows, int OwnRows, BatchApprovalSummary? Approval);

public interface IBatchApprovalReader
{
    /// <summary>The uploads with certificates waiting for approval or a running "approve all", newest first.</summary>
    Task<PagedResult<BatchSummary>> ListAsync(Guid readerId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>The newest "approve all" of the upload, or null if it never had one.</summary>
    Task<BatchApprovalSummary?> LatestAsync(Guid uploadId, CancellationToken cancellationToken = default);
}

/// <summary>Wakes the "approve all" that runs in the background, so that it starts at once.</summary>
public interface IApprovalQueue
{
    void Wake();
}

/// <summary>How long "approve all" waits before it tries a certificate again that failed, for example because signing was down.</summary>
public sealed record BatchApprovalSettings
{
    public static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(10);

    public BatchApprovalSettings(TimeSpan? retryAfter = null)
    {
        var wait = retryAfter ?? DefaultRetryAfter;
        ArgumentOutOfRangeException.ThrowIfLessThan(wait, TimeSpan.Zero, nameof(retryAfter));
        RetryAfter = wait;
    }

    public TimeSpan RetryAfter { get; }
}
