namespace CertVerify.Application.Auditing;

/// <summary>What an audit entry can be about.</summary>
public static class AuditEntities
{
    public const string AuditLog = "AuditLog";
    public const string BulkUpload = "BulkUpload";
    public const string Certificate = "Certificate";
    public const string Exam = "Exam";
    public const string Institution = "Institution";
    public const string Ledger = "Ledger";
    public const string SigningKey = "SigningKey";
    public const string User = "User";
}
