using System.Text.Json;
using CertVerify.Api.Auth;
using CertVerify.Application.Auditing;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Application.PublicVerify;
using CertVerify.Application.Users;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using CertVerify.Domain.VerificationLogs;
using static CertVerify.Api.Auditing.AuditLogEndpoints;
using static CertVerify.Api.BulkUploads.BulkUploadEndpoints;
using static CertVerify.Api.Certificates.CertificateEndpoints;
using static CertVerify.Api.Dashboard.DashboardEndpoints;
using static CertVerify.Api.Documentation.EndpointDescription;
using static CertVerify.Api.Ledger.LedgerEndpoints;
using static CertVerify.Api.MasterData.MasterDataEndpoints;
using static CertVerify.Api.PublicVerify.PublicVerifyEndpoints;
using static CertVerify.Api.Signing.SigningKeyEndpoints;
using static CertVerify.Api.Users.UserEndpoints;

namespace CertVerify.Api.Documentation;

/// <summary>
/// The example bodies and answers of the API description. They are objects of the real types, so a field that is renamed
/// or removed does not compile here. The public checks, the exams and the institutes are those of the demo data
/// (Seed:DemoCertificates), so "Try it out" works with them. Every person, number and token is made up.
/// </summary>
internal static class Examples
{
    private const string Token = "eyJhbGciOiJIUzI1NiIs…";
    private const string NewCertificateNo = "DEB-2026-0000011";
    private const string KeyId = "deb-2026-07";
    private const string OldKeyId = "deb-2026-01";
    private const string EntryHash = "936972f0a1b24e8f6d7c5b3a291807f6e5d4c3b2a19080f7e6d5c4b3a2918070";
    private const string Issuer = "Demo Issuer";
    private const string IssuerEmail = "issuer@certverify.test";

    // The newest SSC exam and the first institute, which every new database holds. A test sends the examples, so these stay right.
    private const string Exam = "SSC 2026";
    private const string School = "Sample Govt. High School";
    private const string SchoolEiin = "100001";
    private static readonly Guid ExamId = new("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b05");
    private static readonly Guid SchoolId = new("9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a01");

    private static readonly Guid CertificateId = new("3f9a1c52-7b0e-4d6a-9c1f-2e8b5a7d4c10");
    private static readonly Guid UploadId = new("7c2e4b18-93d5-4f0a-8e67-1b5d9a3c6f20");
    private static readonly Guid StaffId = new("c81d6f3a-2c47-4e95-a0d8-5f7e1c9b3a30");
    private static readonly Guid IssuerId = new("5e0b7d94-1a3c-4c28-b6f1-8d2a4e7c9f40");
    private static readonly Guid ApproverId = new("a47c3e61-8f2d-4b09-95ea-6c1d7b8e0f50");

    private static readonly DateTimeOffset Morning = new(2026, 12, 21, 4, 42, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Noon = new(2026, 12, 21, 6, 5, 30, TimeSpan.Zero);
    private static readonly DateTimeOffset Night = new(2026, 12, 21, 20, 0, 4, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 21);

    // ---- Auth

    public static LoginRequest Login { get; } = new(IssuerEmail, "the password of this account");

    public static Named<LoginResponse> NextIsTheCode { get; } = new("the app is set up", new(true, Token, false, null, 300));

    public static Named<LoginResponse> NextIsTheSetup { get; } = new("the first login", new(false, null, true, Token, 300));

    public static TwoFactorRequest TwoFactorCode { get; } = new(Token, "492817");

    public static SetupTokenRequest SetupToken { get; } = new(Token);

    public static EnableTwoFactorRequest FirstCode { get; } = new(Token, "492817");

    public static TwoFactorSetupResponse AuthenticatorKey { get; } = new(
        "jbsw y3dp ehpk 3pxp jbsw y3dp ehpk 3pxp",
        "otpauth://totp/DEB%20Certificates%3Aissuer%40certverify.test?secret=JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP&issuer=DEB%20Certificates&digits=6");

    public static AccessTokenResponse AccessToken { get; } = new(Token, 900);

    public static MeResponse Me { get; } = new(IssuerId, Issuer, IssuerEmail, [StaffRoles.Issuer]);

    public static AcceptInviteRequest FirstPassword { get; } = new(Token, "a new password");

    // ---- Certificates

    public static DraftFields Draft { get; } = new(
        ExamId, SchoolId, "104521", "2122334456", nameof(StudentGroup.Science), 4.50m,
        "Tanvir Hasan", "Mahmudul Hasan", "Rehana Parvin", new DateOnly(2010, 8, 2));

    public static StatusResponse IsDraft { get; } = new(CertificateId, CertificateStatus.Draft);

    public static StatusResponse IsWaiting { get; } = new(CertificateId, CertificateStatus.PendingApproval);

    public static ApprovedResponse IsIssued { get; } = new(CertificateId, CertificateStatus.Issued, NewCertificateNo, Noon, KeyId, 12);

    public static RejectRequest Rejection { get; } = new("The father's name is not the one in the records of the Board.");

    public static RevokeRequest Revocation { get; } = new("The result was changed after a re-check of the answer scripts.", NewCertificateNo);

    public static RevokedResponse IsRevoked { get; } = new(CertificateId, CertificateStatus.Revoked, NewCertificateNo, Night, 13);

    public static PagedResult<CertificateSummary> Certificates { get; } = Page(new CertificateSummary
    {
        Id = CertificateId,
        CertificateNo = NewCertificateNo,
        Status = CertificateStatus.Issued,
        ExamName = Exam,
        RollNo = Draft.RollNo!,
        StudentName = Draft.StudentName!,
        InstitutionName = School,
        Gpa = Draft.Gpa!.Value,
        CreatedById = IssuerId,
        CreatedByName = Issuer,
        CreatedAt = Morning,
        SubmittedAt = Morning.AddMinutes(9),
    });

    public static CertificateDetails Certificate { get; } = new()
    {
        Id = CertificateId,
        CertificateNo = NewCertificateNo,
        Status = CertificateStatus.Issued,
        ExamId = ExamId,
        ExamName = Exam,
        InstitutionId = SchoolId,
        InstitutionName = School,
        Eiin = SchoolEiin,
        RollNo = Draft.RollNo!,
        RegistrationNo = Draft.RegistrationNo!,
        StudentGroup = StudentGroup.Science,
        Gpa = Draft.Gpa!.Value,
        StudentName = Draft.StudentName!,
        FatherName = Draft.FatherName!,
        MotherName = Draft.MotherName!,
        DateOfBirth = Draft.DateOfBirth!.Value,
        CreatedById = IssuerId,
        CreatedByName = Issuer,
        CreatedAt = Morning,
        UpdatedAt = Noon,
        SubmittedAt = Morning.AddMinutes(9),
        IssuedAt = Noon,
        ApprovedByName = "Demo Approver",
        KeyId = KeyId,
        Version = 2031,
    };

    public static IReadOnlyList<HistoryResponse> History { get; } =
    [
        new(Morning, Issuer, AuditActions.Create, Json(new { exam = Exam, rollNo = Draft.RollNo })),
        new(Morning.AddMinutes(9), Issuer, AuditActions.Submit, Json(new { rollNo = Draft.RollNo, resubmitted = false })),
        new(Noon, "Demo Approver", AuditActions.Approve, Json(new { certificateNo = NewCertificateNo, kid = KeyId, ledgerSequence = 12 })),
    ];

    // ---- Bulk uploads

    /// <summary>The headings and one row, made from the columns that the upload reads, with an institute of the demo data.</summary>
    public static string UploadedCsv { get; } =
        $"{string.Join(',', UploadColumns.All.Select(c => c.Name))}\r\n"
        + $"{string.Join(',', UploadColumns.All.Select(c => c.Name == UploadColumns.Eiin ? SchoolEiin : c.Example))}\r\n";

    public static BulkUploadSummary CheckedUpload { get; } = new(
        UploadId, "results.csv", BulkUploadStatus.Previewed, 120, 118, 2, 0, 0, Morning, null, IssuerId, Issuer);

    public static BulkUploadSummary ImportingUpload { get; } = CheckedUpload with { Status = BulkUploadStatus.Importing };

    public static BulkUploadSummary ImportedUpload { get; } = CheckedUpload with
    {
        Status = BulkUploadStatus.Completed,
        ImportedRows = 117,
        SkippedRows = 1,
        CompletedAt = Morning.AddMinutes(2),
    };

    public static PagedResult<BulkUploadSummary> Uploads { get; } = Page(ImportedUpload);

    public static PagedResult<RowError> WrongCells { get; } = Page(new RowError(7, UploadColumns.Gpa, "GPA must be between 0.00 and 5.00."));

    public static string ErrorReport { get; } = "Row,Column,Reason\r\n7,\"GPA\",\"GPA must be between 0.00 and 5.00.\"\r\n";

    public static PagedResult<PreviewRow> ValidRows { get; } = Page(new PreviewRow(
        2, Exam, SchoolEiin, School, "104520", "2122334455", StudentGroup.Science, 4.83m,
        "Nusrat Jahan", "Abdul Karim", "Salma Begum", new DateOnly(2010, 5, 14)));

    public static SubmittedResponse Submitted { get; } = new(117);

    public static BatchApprovalSummary RunningApproval { get; } = new(
        new("e2a95c07-6b14-4d3f-8c70-9f1e5d2b7a60"), UploadId, BatchApprovalStatus.Approving, 117, 0, 0, Noon, null, ApproverId, "Demo Approver");

    public static BatchApprovalSummary FinishedApproval { get; } = RunningApproval with
    {
        Status = BatchApprovalStatus.Completed,
        ApprovedRows = 117,
        CompletedAt = Noon.AddSeconds(4),
    };

    public static PagedResult<BatchSummary> Batches { get; } = Page(new BatchSummary(UploadId, "results.csv", Issuer, Morning, 117, 0, null));

    // ---- Exams and institutes

    public static IReadOnlyList<ExamResponse> Exams { get; } =
        [new(ExamId, "SSC", 2026, Exam), new(new("6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b06"), "HSC", 2026, "HSC 2026")];

    public static ExamFields NewExam { get; } = new("SSC", 2027);

    public static ExamResponse AddedExam { get; } = new(new("0d4b8f26-5e91-4a7c-b3d2-7c6f1e9a8b70"), "SSC", 2027, "SSC 2027");

    public static InstitutionFields NewInstitute { get; } = new("100005", "Sample City School", "Khulna");

    public static InstitutionItem Institute { get; } = new(new("4f7a2d90-c3b8-4e15-96fd-0a8e5b1c7d80"), "100005", "Sample City School", "Khulna", IsActive: true);

    public static PagedResult<InstitutionItem> Institutes { get; } = Page(Institute);

    public static InstitutionChange CloseInstitute { get; } = new(IsActive: false);

    public static InstitutionItem ClosedInstitute { get; } = Institute with { IsActive = false };

    // ---- Staff accounts

    public static StaffFields NewStaff { get; } = new("Nadia Islam", "nadia.islam@example.org", [StaffRoles.Approver]);

    public static InviteResponse Invitation { get; } = new(StaffId, Token, Morning.AddDays(3));

    public static StaffChange NewRoles { get; } = new([StaffRoles.Approver, StaffRoles.Auditor], IsActive: true);

    public static StaffResponse Staff { get; } = new(
        StaffId, "Nadia Islam", "nadia.islam@example.org", [StaffRoles.Approver, StaffRoles.Auditor], StaffState.Active, Morning, Noon);

    public static PagedResult<StaffResponse> AllStaff { get; } = Page(Staff);

    // ---- Dashboard and audit log

    public static DashboardResponse Dashboard { get; } = new(
        new CertificateCounts(1, 1, 10, 1),
        new VerificationCounts(24, 2, 0, 3),
        [new RecentVerificationResponse(Noon, VerificationResult.Authentic, VerificationMethod.Qr, "DEB-2026-0000001")],
        new LedgerSummary(LedgerStatus.Healthy, Night));

    public static PagedResult<AuditLogResponse> AuditLog { get; } = Page(new AuditLogResponse(
        5012, Noon, ApproverId, "Demo Approver", "approver@certverify.test", AuditActions.Approve, AuditEntities.Certificate, CertificateId.ToString(),
        NewCertificateNo, Json(new { certificateNo = NewCertificateNo, kid = KeyId, ledgerSequence = 12 }), "203.0.113.7"));

    public static string AuditLogCsv { get; } =
        "\"Time (Bangladesh)\",\"Name\",\"Email\",\"Action\",\"About\",\"Record\",\"Certificate\",\"Details\",\"IP address\"\r\n"
        + $"\"2026-12-21 12:05:30\",\"Demo Approver\",\"approver@certverify.test\",\"Approve\",\"Certificate\",\"{CertificateId}\",\"{NewCertificateNo}\",\"\",\"203.0.113.7\"\r\n";

    // ---- Ledger and signing keys

    public static LedgerHealthResponse HealthyLedger { get; } = new(LedgerStatus.Healthy, Night, 13, null, null);

    public static LedgerHeadResponse LedgerHead { get; } = new(Night, 13, EntryHash);

    public static LedgerEntryResponse LedgerEntry { get; } = new(1, EntryHash);

    public static PagedResult<DailyRootResponse> DailyRoots { get; } =
        Page(new DailyRootResponse(Day, "a8f3e2d1c0b9a8f7e6d5c4b3a2918070f6e5d4c3b2a19080f7e6d5c4b3a29180", 1, 13, 13));

    public static SigningKeysResponse SigningKeys { get; } = new(
        [
            new SigningKeyResponse(KeyId, "ES256", SigningKeyStatus.Active, Morning.AddDays(-160), null, 2, IsTrusted: true),
            new SigningKeyResponse(OldKeyId, "ES256", SigningKeyStatus.Retired, Morning.AddDays(-350), Morning.AddDays(-160), 21400, IsTrusted: true),
        ],
        new ServerKeyResponse(KeyId, "3f1c9a7e5d2b8046f1e3c5a79b0d2f4e6a8c1b3d5f7092e4a6c8b0d1f3e5a7c9", SigningKeyStatus.Active));

    public static RotateRequest NewKey { get; } = new(KeyId);

    // ---- Public checks: these certificates are in the demo data

    public static NumberSearch ByNumber { get; } = new("DEB-2026-0000001", "2024000101");

    public static ExamSearch ByExam { get; } = new("SSC", 2024, "241001", "2024000101");

    public static QrRequest ByQr { get; } = new("https://verify.example/v/8hK2pQ9xLm3A#eyJhbGciOiJFUzI1NiIs…", "Web");

    public static Named<VerifyResponse> Authentic { get; } = new("Authentic", new(
        VerificationResult.Authentic,
        Noon,
        new PublicCertificate("DEB-2026-0000001", "Ayesha Rahman", "SSC", 2024, "Science", School, SchoolEiin, 5.00m, Day),
        RevokedAt: null,
        KeyId));

    public static Named<VerifyResponse> Revoked { get; } = new("Revoked", new(
        VerificationResult.Revoked,
        Noon,
        new PublicCertificate("DEB-2026-0000010", "Kamrul Ahsan", "SSC", 2024, "BusinessStudies", "Sample Ideal School", "100004", 3.50m, Day),
        RevokedAt: Day,
        KeyId));

    public static Named<VerifyResponse> Invalid { get; } = new("Invalid", new(VerificationResult.Invalid, Noon, null, null, null));

    public static Named<VerifyResponse> Tampered { get; } = new("Tampered", new(VerificationResult.Tampered, Noon, null, null, null));

    /// <summary>The point is the example key of RFC 7515, appendix A.3.</summary>
    public static KeySet PublicKeys { get; } = new(
        [new PublicKey(KeyId, "EC", "P-256", "sig", "ES256", "f83OJ3D2xF1Bg8vub9tLe1gHMzV76e8Tus9uPHvRVEU", "x_FEzRu9m36HLN_tue659LNpXW6pCyStikYjKIWI5a0")]);

    private static PagedResult<T> Page<T>(T item) => new([item], Page: 1, PageSize: 20, TotalCount: 1);

    private static JsonElement Json(object details) => JsonSerializer.SerializeToElement(details);
}
