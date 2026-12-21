
using Bogus;
using CertVerify.Tools.TestData.Generators;
using CertVerify.Tools.TestData.Writers;
using CertVerify.Tools.TestData.Models;

Randomizer.Seed = new Random(2026);

try
{
    string outputFolder = "./testdata";

    if (args.Length >= 2 && args[0] == "--out")
    {
        outputFolder = args[1];
    }

    Directory.CreateDirectory(outputFolder);

    Console.WriteLine("Generating test data...");

    var studentGenerator = new StudentDataGenerator();
    var institutionGenerator = new InstitutionGenerator();
    var errorGenerator = new ErrorDataGenerator();

    var csvWriter = new CsvFileWriter();
    var excelWriter = new ExcelFileWriter();

    int currentYear = DateTime.Now.Year;

    // Generate 30 institutions
    var institutions = institutionGenerator.GenerateInstitutions();

    // Generate 10,000 student records
    var allStudents = Enumerable.Range(1, 10000)
        .Select(index => studentGenerator.GenerateStudent(index, currentYear))
        .ToList();

    // Prepare valid student records
    var validStudents = allStudents.Take(500).ToList();

    // Prepare large dataset
    var largeStudents = allStudents;

    // Generate 50 records with exactly one known mistake each
    var expectations = new List<ErrorExpectation>();

    var errorStudents = errorGenerator.GenerateErrors(
        validStudents,
        expectations
    );

    // Generate 20 records without GPA column
    var missingColumnStudents = allStudents.Skip(500).Take(20).ToList();

    // Write institutions.csv
    csvWriter.WriteInstitutions(
        Path.Combine(outputFolder, "institutions.csv"),
        institutions
    );

    // Write valid_500.xlsx
    excelWriter.WriteStudents(
        Path.Combine(outputFolder, "valid_500.xlsx"),
        validStudents
    );

    // Write errors_mixed.xlsx
    excelWriter.WriteStudents(
        Path.Combine(outputFolder, "errors_mixed.xlsx"),
        errorStudents
    );

    // Write errors_expected.csv
    csvWriter.WriteExpectations(
        Path.Combine(outputFolder, "errors_expected.csv"),
        expectations
    );

    // Write missing_column.csv
    csvWriter.WriteStudentsWithoutGPA(
        Path.Combine(outputFolder, "missing_column.csv"),
        missingColumnStudents
    );

    // Write large_10000.csv
    csvWriter.WriteStudents(
        Path.Combine(outputFolder, "large_10000.csv"),
        largeStudents
    );

    Console.WriteLine();
    Console.WriteLine("Test data generation completed successfully!");
    Console.WriteLine();

    Console.WriteLine($"institutions.csv: {institutions.Count} rows");
    Console.WriteLine($"valid_500.xlsx: {validStudents.Count} rows");
    Console.WriteLine($"errors_mixed.xlsx: {errorStudents.Count} rows");
    Console.WriteLine($"errors_expected.csv: {expectations.Count} rows");
    Console.WriteLine($"missing_column.csv: {missingColumnStudents.Count} rows");
    Console.WriteLine($"large_10000.csv: {largeStudents.Count} rows");

    Console.WriteLine();
    Console.WriteLine($"Output folder: {Path.GetFullPath(outputFolder)}");
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    Environment.ExitCode = 1;
}
