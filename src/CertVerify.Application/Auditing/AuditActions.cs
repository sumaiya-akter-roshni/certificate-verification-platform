namespace CertVerify.Application.Auditing;

/// <summary>Action names used in the audit log, so filters always match.</summary>
public static class AuditActions
{
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Delete = "Delete";
    public const string Submit = "Submit";
    public const string Approve = "Approve";
    public const string Reject = "Reject";
    public const string Revoke = "Revoke";
    public const string BulkUpload = "BulkUpload";

    /// <summary>The Issuer started the import of an upload (US-13).</summary>
    public const string Import = "Import";

    /// <summary>The last row of an upload was imported or skipped.</summary>
    public const string ImportCompleted = "ImportCompleted";

    /// <summary>An Approver started "approve all" for the waiting certificates of an upload (US-14).</summary>
    public const string ApproveBatch = "ApproveBatch";

    /// <summary>No certificate of the batch is left for that "approve all".</summary>
    public const string ApproveBatchCompleted = "ApproveBatchCompleted";

    /// <summary>That "approve all" stopped: a certificate failed 3 times, or its Approver may no longer approve.</summary>
    public const string ApproveBatchFailed = "ApproveBatchFailed";

    public const string KeyRotation = "KeyRotation";
    public const string LedgerCheck = "LedgerCheck";
    public const string TwoFactorEnabled = "TwoFactorEnabled";
    public const string RefreshTokenReused = "RefreshTokenReused";

    /// <summary>The QR or PDF of a certificate.</summary>
    public const string Download = "Download";

    /// <summary>The audit log itself, as CSV.</summary>
    public const string Export = "Export";

    public static IReadOnlyList<string> All { get; } =
    [
        Login, LoginFailed, Logout, Create, Update, Delete, Submit, Approve, Reject, Revoke, BulkUpload, Import, ImportCompleted, ApproveBatch, ApproveBatchCompleted, ApproveBatchFailed, KeyRotation, LedgerCheck,
        TwoFactorEnabled, RefreshTokenReused, Download, Export,
    ];
}
