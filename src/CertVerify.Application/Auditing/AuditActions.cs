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
        Login, LoginFailed, Logout, Create, Update, Delete, Submit, Approve, Reject, Revoke, BulkUpload, KeyRotation, LedgerCheck,
        TwoFactorEnabled, RefreshTokenReused, Download, Export,
    ];
}
