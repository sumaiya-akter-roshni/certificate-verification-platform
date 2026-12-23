namespace CertVerify.Domain.BulkUploads;

/// <summary>
/// One "approve all" of a bulk upload (US-14). Each certificate is still approved, numbered and signed on its own; this
/// row records who asked, how many certificates it set out to approve, how many it approved so far, and how many it left
/// because the Approver created them. A batch can be approved again later, for certificates sent again.
/// </summary>
public class BatchApproval
{
    public Guid Id { get; set; }
    public Guid BulkUploadId { get; set; }
    public Guid ApproverId { get; set; }
    public BatchApprovalStatus Status { get; set; }

    /// <summary>The certificates waiting for approval when it started, without the Approver's own.</summary>
    public int TotalRows { get; set; }

    /// <summary>Raised in the transaction of each approval, so it is never more or less than what was approved.</summary>
    public int ApprovedRows { get; set; }

    /// <summary>The waiting certificates that the Approver created: left for another Approver.</summary>
    public int SkippedRows { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>
/// `Approving`: it is running. `Completed`: no certificate is left to approve. `Failed`: it stopped, and the file can be approved again
/// for the rest.
/// </summary>
public enum BatchApprovalStatus : short
{
    Approving = 0,
    Completed = 1,
    Failed = 2,
}
