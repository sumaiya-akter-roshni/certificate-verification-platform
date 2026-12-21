using System.Globalization;
using CertVerify.Application.Certificates.Documents;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CertVerify.Infrastructure.Documents;

/// <summary>The digital certificate: one A4 page with the data, the QR and how to verify it.</summary>
internal sealed class CertificatePdf : ICertificatePdf
{
    private const string Ink = "#1F2A44";
    private const string Muted = "#5B6475";
    private const string Accent = "#0F5C4D";
    private const string LatinFont = "Lato"; // comes with QuestPDF; it has no Bangla letters
    private const string BanglaFont = "Noto Sans Bengali";
    private const string BanglaFontFile = "NotoSansBengali-SemiBold.ttf";

    static CertificatePdf()
    {
        // QuestPDF is free under its Community licence for this project.
        QuestPDF.Settings.License = LicenseType.Community;

        using var font = typeof(CertificatePdf).Assembly.GetManifestResourceStream(BanglaFontFile)
            ?? throw new InvalidOperationException($"The font {BanglaFontFile} is missing from the program.");
        FontManager.RegisterFontFromStream(font);
    }

    public byte[] Render(CertificateDocument document, byte[] qrPng)
    {
        ArgumentNullException.ThrowIfNull(document);

        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontFamily(LatinFont, BanglaFont).FontSize(11).FontColor(Ink));

            page.Content().Border(1.5f).BorderColor(Accent).Padding(28).Column(column =>
            {
                column.Spacing(14);
                column.Item().AlignCenter().Text("Dhaka Education Board").FontSize(15).SemiBold();
                column.Item().AlignCenter().Text("Digital Academic Certificate").FontSize(22).Bold().FontColor(Accent);
                column.Item().AlignCenter().Text($"{document.Exam} · {document.Group}").FontSize(13);
                column.Item().AlignCenter().Text(t =>
                {
                    t.Span("Certificate no. ").FontColor(Muted);
                    t.Span(document.CertificateNo).Bold();
                });

                column.Item().PaddingTop(6).LineHorizontal(0.75f).LineColor(Colors.Grey.Lighten1);
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(150);
                        c.RelativeColumn();
                    });
                    foreach (var (label, value) in Rows(document))
                    {
                        table.Cell().PaddingVertical(4).Text(label).FontColor(Muted);
                        table.Cell().PaddingVertical(4).Text(value).SemiBold();
                    }
                });
                column.Item().LineHorizontal(0.75f).LineColor(Colors.Grey.Lighten1);

                column.Item().Row(row =>
                {
                    row.ConstantItem(170).Image(qrPng);
                    row.RelativeItem().PaddingLeft(18).AlignMiddle().Column(verify =>
                    {
                        verify.Spacing(6);
                        verify.Item().Text("Check that this certificate is genuine").Bold();
                        verify.Item().Text("Scan the QR code with a phone camera, or open:").FontColor(Muted);
                        verify.Item().Text(document.VerifyUrl).FontColor(Accent);
                        verify.Item().Text("The QR carries the Board's digital signature, so the mobile app can check it without internet.")
                            .FontSize(9).FontColor(Muted);
                        verify.Item().Text($"Signed with key {document.KeyId}").FontSize(9).FontColor(Muted);
                    });
                });
            });
        })).GeneratePdf();
    }

    private static IEnumerable<(string Label, string Value)> Rows(CertificateDocument d)
    {
        yield return ("Student name", d.StudentName);
        yield return ("Father's name", d.FatherName);
        yield return ("Mother's name", d.MotherName);
        yield return ("Date of birth", d.DateOfBirth.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
        yield return ("Roll / Registration", $"{d.RollNo} / {d.RegistrationNo}");
        yield return ("Institution", $"{d.InstitutionName} (EIIN {d.InstitutionEiin})");
        yield return ("GPA", d.Gpa);
        yield return ("Date of issue", d.IssueDate.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
    }
}
