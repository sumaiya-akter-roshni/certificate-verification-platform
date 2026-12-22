using System.Globalization;
using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using FluentValidation;

namespace CertVerify.Application.BulkUploads;

/// <summary>
/// FR-BULK-03: checks every row of an uploaded file with the rules of a draft typed by hand, and finds a roll
/// that an earlier row of the same exam already has. The checks that need the database get their data as arguments.
/// </summary>
public sealed class BulkRowChecks(IValidator<DraftFields> validator, TimeProvider clock)
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "yyyy-M-d"];

    private static readonly Dictionary<string, string> ColumnOfField = new()
    {
        [nameof(DraftFields.RollNo)] = UploadColumns.RollNo,
        [nameof(DraftFields.RegistrationNo)] = UploadColumns.RegistrationNo,
        [nameof(DraftFields.StudentGroup)] = UploadColumns.StudentGroup,
        [nameof(DraftFields.Gpa)] = UploadColumns.Gpa,
        [nameof(DraftFields.StudentName)] = UploadColumns.StudentName,
        [nameof(DraftFields.FatherName)] = UploadColumns.FatherName,
        [nameof(DraftFields.MotherName)] = UploadColumns.MotherName,
        [nameof(DraftFields.DateOfBirth)] = UploadColumns.DateOfBirth,
    };

    private static readonly string ExamTypes = UploadColumns.OneOf(Enum.GetNames<ExamType>().Select(type => type.ToUpperInvariant()));

    /// <summary>The same words in the preview and in the import, which skips a row whose institute was switched off since.</summary>
    public static string NotActive(string eiin) => $"The institute with the EIIN {eiin} is not active.";

    public RowChecks Check(IEnumerable<UploadRow> rows, IReadOnlyList<ExamItem> exams, IReadOnlyList<InstitutionItem> institutions)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(exams);
        ArgumentNullException.ThrowIfNull(institutions);
        var examOf = exams.ToDictionary(exam => (exam.Type, exam.Year));
        var institutionOf = institutions.ToDictionary(institution => institution.Eiin, StringComparer.Ordinal);
        var firstRowOfRoll = new Dictionary<(Guid ExamId, string RollNo), int>();
        var valid = new List<ValidRow>();
        var errors = new List<RowError>();

        foreach (var row in rows.OrderBy(row => row.RowNumber))
        {
            var cells = new Cells(row);
            var exam = FindExam(cells, examOf);
            var institution = FindInstitution(cells, institutionOf);
            var gpa = cells.Parse(UploadColumns.Gpa, ParseGpa, $"The GPA is a number, like {Example(UploadColumns.Gpa)}.");
            var dateOfBirth = cells.Parse(UploadColumns.DateOfBirth, ParseDate, $"Write the date of birth as year-month-day, like {Example(UploadColumns.DateOfBirth)}.");
            var fields = new DraftFields(
                exam?.Id,
                institution?.Id,
                cells[UploadColumns.RollNo],
                cells[UploadColumns.RegistrationNo],
                GroupName(cells[UploadColumns.StudentGroup]),
                gpa,
                cells[UploadColumns.StudentName],
                cells[UploadColumns.FatherName],
                cells[UploadColumns.MotherName],
                dateOfBirth);

            // The exam and the institute were looked up above, with messages about the cells of the file.
            foreach (var failure in validator.Validate(fields).Errors)
            {
                if (ColumnOfField.TryGetValue(failure.PropertyName, out var column) && !cells.HasError(column))
                {
                    cells.Error(column, failure.ErrorMessage);
                }
            }

            if (exam is not null && !cells.HasError(UploadColumns.RollNo))
            {
                var roll = (exam.Id, fields.RollNo!);
                if (firstRowOfRoll.TryGetValue(roll, out var first))
                {
                    cells.Error(UploadColumns.RollNo, $"{exam.DisplayName} roll {fields.RollNo} is already in row {first} of this file.");
                }
                else
                {
                    firstRowOfRoll.Add(roll, row.RowNumber);
                }
            }

            if (cells.Errors.Count == 0)
            {
                valid.Add(new ValidRow(row.RowNumber, exam!, fields));
            }
            else
            {
                errors.AddRange(cells.Errors);
            }
        }

        return new RowChecks(valid, errors);
    }

    /// <summary>SSC or HSC in any case, by name only: Enum.TryParse would also take "0" or "1".</summary>
    private static readonly Dictionary<string, ExamType> ExamTypeOf =
        Enum.GetValues<ExamType>().ToDictionary(type => type.ToString(), StringComparer.OrdinalIgnoreCase);

    private ExamItem? FindExam(Cells cells, Dictionary<(ExamType, short), ExamItem> examOf)
    {
        ExamType? type = ExamTypeOf.TryGetValue(cells[UploadColumns.ExamType], out var known) ? known : null;
        if (type is null)
        {
            cells.Error(UploadColumns.ExamType, $"Enter {ExamTypes}.");
        }

        if (!short.TryParse(cells[UploadColumns.ExamYear], NumberStyles.None, CultureInfo.InvariantCulture, out var year))
        {
            cells.Error(UploadColumns.ExamYear, $"Enter the year of the exam, like {Example(UploadColumns.ExamYear)}.");
            return null;
        }

        if (type is null)
        {
            return null;
        }

        if (!examOf.TryGetValue((type.Value, year), out var exam))
        {
            cells.Error(UploadColumns.ExamYear, $"{type.Value.ToString().ToUpperInvariant()} {year} is not listed under Exams and institutes.");
            return null;
        }

        if (exam.Year > clock.GetUtcNow().Year)
        {
            cells.Error(UploadColumns.ExamYear, "The passing year cannot be in the future.");
            return null;
        }

        return exam;
    }

    private static InstitutionItem? FindInstitution(Cells cells, Dictionary<string, InstitutionItem> institutionOf)
    {
        var eiin = cells[UploadColumns.Eiin];
        string? problem = null;
        if (eiin.Length == 0)
        {
            problem = "Enter the EIIN of the institute.";
        }
        else if (!IsEiin(eiin))
        {
            problem = $"The EIIN has {InstitutionFieldsValidator.EiinLength} digits.";
        }
        else if (!institutionOf.TryGetValue(eiin, out var institution))
        {
            problem = $"No institute has the EIIN {eiin}.";
        }
        else if (!institution.IsActive)
        {
            problem = NotActive(eiin);
        }
        else
        {
            return institution;
        }

        cells.Error(UploadColumns.Eiin, problem);
        return null;
    }

    /// <summary>The EIINs of the rows that can name an institute, to look up in one query.</summary>
    public static IReadOnlyList<string> Eiins(IEnumerable<UploadRow> rows) =>
        [.. rows.Select(row => row.Cells.GetValueOrDefault(UploadColumns.Eiin, "").Trim()).Where(IsEiin).Distinct(StringComparer.Ordinal)];

    private static bool IsEiin(string value) => value.Length == InstitutionFieldsValidator.EiinLength && value.All(char.IsAsciiDigit);

    private static decimal? ParseGpa(string value) =>
        decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var gpa) ? gpa : null;

    private static DateOnly? ParseDate(string value) =>
        DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    /// <summary>The name as the enum writes it, so "science" is stored as "Science". Anything else is left for the validator.</summary>
    private static string GroupName(string value) =>
        Enum.GetNames<StudentGroup>().FirstOrDefault(name => name.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? value;

    private static string Example(string column) => UploadColumns.All.Single(c => c.Name == column).Example;

    /// <summary>The trimmed cells of one row and the errors found in them, at most one for each column.</summary>
    private sealed class Cells(UploadRow row)
    {
        public List<RowError> Errors { get; } = [];

        /// <summary>Trimmed once: each cell is read several times.</summary>
        private readonly Dictionary<string, string> _values = row.Cells.ToDictionary(cell => cell.Key, cell => cell.Value.Trim(), StringComparer.Ordinal);

        public string this[string column] => _values.TryGetValue(column, out var value) ? value : "";

        public bool HasError(string column) => Errors.Exists(error => error.Column == column);

        public void Error(string column, string message) => Errors.Add(new RowError(row.RowNumber, column, message));

        /// <summary>An empty cell is null, so the validator says that the value is missing. A cell it cannot read is an error here.</summary>
        public T? Parse<T>(string column, Func<string, T?> parse, string message)
            where T : struct
        {
            var value = this[column];
            if (value.Length == 0)
            {
                return null;
            }

            var parsed = parse(value);
            if (parsed is null)
            {
                Error(column, message);
            }

            return parsed;
        }
    }
}
