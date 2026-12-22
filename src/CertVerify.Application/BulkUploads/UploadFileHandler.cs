using System.Globalization;
using System.Security.Cryptography;
using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Application.Mapping;
using CertVerify.Application.MasterData;
using CertVerify.Domain.BulkUploads;

namespace CertVerify.Application.BulkUploads;

public enum UploadStatus
{
    Done,
    /// <summary>The file as a whole cannot be used. <see cref="UploadResult.Message"/> says why; nothing is saved.</summary>
    Invalid,
    TooLarge,
}

public sealed record UploadResult(UploadStatus Status, BulkUploadSummary? Upload = null, string? Message = null);

/// <summary>
/// US-12 (FR-BULK-02 to 04): an Issuer uploads an .xlsx or .csv file. Every row is checked, and the rows and the
/// reasons for the wrong ones are kept for the preview and the import. The file itself is not kept.
/// </summary>
public sealed class UploadFileHandler(
    IUploadFileReader files,
    BulkRowChecks checks,
    IMasterDataReader masterData,
    ICertificateRepository certificates,
    IBulkUploadRepository uploads,
    IBulkUploadReader reader,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IMapper mapper,
    TimeProvider clock)
{
    public const int MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>NFR-PERF-02 asks for an import of 10,000 rows. A file of 10 MB could hold ten times as many.</summary>
    public const int MaxRows = 10_000;

    /// <summary>A file of nothing but mistakes could fill the database; the first reasons are enough to fix it.</summary>
    public const int MaxStoredErrors = 10_000;

    public static readonly string TooLargeMessage = $"The file is larger than {MaxFileBytes / 1024 / 1024} MB. Split it into smaller files.";

    private const int MaxFileNameLength = 260;
    private const string SaveFromExcel = "Save it from Excel as .xlsx or .csv.";
    private static readonly byte[] ZipStart = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] OldExcelStart = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    public async Task<UploadResult> HandleAsync(string? fileName, byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var userId = currentUser.UserId ?? throw new InvalidOperationException("An upload needs a logged-in user.");
        var name = BaseName(fileName);
        if (KindOf(name) is not { } kind)
        {
            return Invalid("Choose an .xlsx or .csv file.");
        }

        if (name!.Length > MaxFileNameLength)
        {
            return Invalid($"The file name is longer than {MaxFileNameLength} characters.");
        }

        if (content.Length > MaxFileBytes)
        {
            return new UploadResult(UploadStatus.TooLarge, Message: TooLargeMessage);
        }

        if (content.Length == 0)
        {
            return Invalid("The file is empty.");
        }

        if (WrongContent(kind, content) is { } wrong)
        {
            return Invalid(wrong);
        }

        var read = files.Read(new MemoryStream(content, writable: false), kind, MaxRows);
        if (read.Problem != SheetProblem.None)
        {
            return Invalid(ProblemOf(read));
        }

        var (rows, problem) = RowsOf(read.Sheet!);
        if (problem is not null)
        {
            return Invalid(problem);
        }

        var exams = await masterData.ListExamsAsync(cancellationToken);
        var institutions = await masterData.FindInstitutionsAsync(BulkRowChecks.Eiins(rows), cancellationToken);
        var checkedRows = checks.Check(rows, exams, institutions);
        var saved = await certificates.FindSavedRollsAsync([.. checkedRows.Valid.Select(row => (row.Exam.Id, row.Fields.RollNo!))], cancellationToken);
        checkedRows = checkedRows.WithoutSaved(saved);

        var upload = new BulkUpload
        {
            Id = Guid.NewGuid(),
            FileName = name,
            FileHash = SHA256.HashData(content),
            UploadedById = userId,
            Status = BulkUploadStatus.Previewed,
            TotalRows = rows.Count,
            ValidRows = checkedRows.Valid.Count,
            InvalidRows = checkedRows.InvalidRows,
            UploadedAt = clock.GetUtcNow(),
        };

        await using (var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            await uploads.AddAsync(upload, cancellationToken);
            await audit.WriteAsync(
                new AuditEntry(AuditActions.BulkUpload, AuditEntities.BulkUpload, upload.Id.ToString(), new
                {
                    fileName = upload.FileName,
                    totalRows = upload.TotalRows,
                    validRows = upload.ValidRows,
                    invalidRows = upload.InvalidRows,
                }),
                cancellationToken);
            await uploads.AddRowsAsync(
                mapper.Map<IReadOnlyList<BulkUploadRow>>(checkedRows.Valid, o => o.Items[BulkUploadProfile.UploadId] = upload.Id),
                mapper.Map<IReadOnlyList<BulkUploadRowError>>(checkedRows.Errors.Take(MaxStoredErrors), o => o.Items[BulkUploadProfile.UploadId] = upload.Id),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new UploadResult(UploadStatus.Done, await reader.FindAsync(upload.Id, cancellationToken));
    }

    /// <summary>
    /// A browser may send the name with a path, such as C:\fakepath\results.csv. Only the name is kept, without
    /// control or direction characters, which could hide its real end ("report\u202Exslx.csv" shows as "reportvsc.xlsx").
    /// </summary>
    private static string? BaseName(string? fileName) =>
        fileName is null ? null
        : new string([.. fileName.Split('/', '\\')[^1].Where(c => !char.IsControl(c) && !IsDirectionCharacter(c))]).Trim() is { Length: > 0 } name ? name
        : null;

    private static bool IsDirectionCharacter(char c) => c is '\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');

    private static string ProblemOf(SheetReadResult read) => read.Problem switch
    {
        SheetProblem.TooManyRows => string.Create(CultureInfo.InvariantCulture, $"The file has more than {MaxRows:N0} rows. Split it into smaller files."),
        SheetProblem.TooManyColumns => $"The file has more than {SheetLimits.MaxColumns} columns. The template has {UploadColumns.All.Count}.",
        SheetProblem.CellTooLong when read.RowNumber == 0 => string.Create(
            CultureInfo.InvariantCulture,
            $"A cell or note in the file has more than {SheetLimits.MaxCellLength:N0} characters. No column of the template takes that many."),
        SheetProblem.CellTooLong => string.Create(
            CultureInfo.InvariantCulture,
            $"Row {read.RowNumber} has a cell of more than {SheetLimits.MaxCellLength:N0} characters. No column of the template takes that many."),
        SheetProblem.TooManyBlankRows => string.Create(
            CultureInfo.InvariantCulture,
            $"The file has more than {MaxRows * SheetLimits.RowsReadPerAllowedRow:N0} rows, most of them blank. Delete the blank rows below the last student and save it again."),
        _ => "The file could not be read. Save it again from Excel as .xlsx or .csv.",
    };

    private static UploadFileKind? KindOf(string? name) => name switch
    {
        not null when name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) => UploadFileKind.Xlsx,
        not null when name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) => UploadFileKind.Csv,
        _ => null,
    };

    /// <summary>The first bytes say what a file is, whatever its name says (an old .xls renamed, a workbook named .csv).</summary>
    private static string? WrongContent(UploadFileKind kind, byte[] content)
    {
        var start = content.AsSpan();
        var isWorkbook = start.StartsWith(ZipStart) || start.StartsWith(OldExcelStart);
        if (kind == UploadFileKind.Xlsx)
        {
            return start.StartsWith(ZipStart) ? null : $"This is not an Excel workbook. {SaveFromExcel}";
        }

        // A text file has no zero bytes, except one saved as UTF-16, which starts with its byte order mark.
        var isUtf16 = start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || start.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]);
        var hasZeroBytes = start[..Math.Min(start.Length, 8192)].Contains((byte)0);
        return isWorkbook || (hasZeroBytes && !isUtf16) ? $"This is not a CSV text file. {SaveFromExcel}" : null;
    }

    /// <summary>Finds each column of the template by its heading, in any order and case. Other columns are left alone.</summary>
    private static (IReadOnlyList<UploadRow> Rows, string? Problem) RowsOf(UploadSheet sheet)
    {
        if (sheet.Headings.Count == 0)
        {
            return ([], "The file is empty.");
        }

        var indexOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < sheet.Headings.Count; i++)
        {
            var column = UploadColumns.All.FirstOrDefault(c => c.Name.Equals(sheet.Headings[i].Trim(), StringComparison.OrdinalIgnoreCase));
            if (column is not null && !indexOf.TryAdd(column.Name, i))
            {
                return ([], $"The column {column.Name} is in the file twice.");
            }
        }

        var missing = UploadColumns.All.Select(c => c.Name).Where(name => !indexOf.ContainsKey(name)).ToList();
        if (missing.Count > 0)
        {
            return ([], missing.Count == 1
                ? $"The file has no column {missing[0]}."
                : $"The file has no columns {UploadColumns.AllOf(missing)}.");
        }

        if (sheet.Rows.Count == 0)
        {
            return ([], "The file has no rows below the headings.");
        }

        return ([.. sheet.Rows.Select(row => new UploadRow(row.RowNumber, indexOf.ToDictionary(c => c.Key, c => row.Cells[c.Value])))], null);
    }

    private static UploadResult Invalid(string message) => new(UploadStatus.Invalid, Message: message);
}
