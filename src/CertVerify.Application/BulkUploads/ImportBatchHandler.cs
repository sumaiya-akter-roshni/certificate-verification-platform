using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.BulkUploads;

/// <summary>
/// One batch of an import (US-13): the next rows of an upload become drafts of the Issuer who uploaded it, in one
/// transaction that also removes those rows. A server that stops between two batches loses nothing and makes no
/// draft twice: the next batch starts at the first row that is left.
/// </summary>
/// <remarks>
/// A row is skipped, with its reason in the error report, when a certificate with its exam and roll was saved after
/// the preview, or when its institute was switched off since. Those are the checks of a typed draft that can change
/// after the preview; the others depend only on the row itself.
/// </remarks>
public sealed class ImportBatchHandler(
    IBulkUploadRepository uploads,
    IMasterDataReader masterData,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    ImportSettings settings,
    TimeProvider clock)
{
    /// <returns>True when rows are left for another batch.</returns>
    public async Task<bool> HandleAsync(Guid uploadId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var upload = await uploads.FindForImportAsync(uploadId, cancellationToken);
        if (upload is not { Status: BulkUploadStatus.Importing })
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var rows = await uploads.NextRowsAsync(uploadId, settings.BatchSize, cancellationToken);
        if (rows.Count > 0)
        {
            var (drafts, entries, skipped) = await SortAsync(upload, rows, now, cancellationToken);
            await uploads.ImportRowsAsync(uploadId, rows[^1].RowNumber, drafts, skipped, cancellationToken);
            await audit.WriteManyAsync(entries, cancellationToken);
            upload.ImportedRows += drafts.Count;
            upload.SkippedRows += skipped.Count;
        }

        var more = rows.Count == settings.BatchSize && await uploads.HasRowsAsync(uploadId, cancellationToken);
        if (more)
        {
            await uploads.SaveAsync(cancellationToken);
        }
        else
        {
            upload.Status = BulkUploadStatus.Completed;
            upload.CompletedAt = now;
            await audit.WriteAsync(
                new AuditEntry(
                    AuditActions.ImportCompleted, AuditEntities.BulkUpload, uploadId.ToString(),
                    new { imported = upload.ImportedRows, skipped = upload.SkippedRows, invalid = upload.InvalidRows },
                    ActorId: upload.UploadedById),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return more;
    }

    private async Task<(List<Certificate> Drafts, List<AuditEntry> Entries, List<BulkUploadRowError> Skipped)> SortAsync(
        BulkUpload upload, IReadOnlyList<BulkUploadRow> rows, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var taken = await uploads.RowsWithSavedRollAsync(upload.Id, rows[^1].RowNumber, cancellationToken);
        var exams = new Dictionary<Guid, ExamItem>();
        var institutions = new Dictionary<Guid, InstitutionItem?>();
        foreach (var row in rows)
        {
            if (!exams.ContainsKey(row.ExamId))
            {
                exams[row.ExamId] = await masterData.FindExamAsync(row.ExamId, cancellationToken)
                    ?? throw new InvalidOperationException($"Exam {row.ExamId} of upload {upload.Id} does not exist.");
            }

            if (!institutions.ContainsKey(row.InstitutionId))
            {
                institutions[row.InstitutionId] = await masterData.FindInstitutionAsync(row.InstitutionId, cancellationToken);
            }
        }

        var drafts = new List<Certificate>();
        var entries = new List<AuditEntry>();
        var skipped = new List<BulkUploadRowError>();
        foreach (var row in rows)
        {
            if (institutions[row.InstitutionId] is not { IsActive: true } institution)
            {
                skipped.Add(Skipped(row, UploadColumns.Eiin, BulkRowChecks.NotActive(institutions[row.InstitutionId]?.Eiin ?? "")));
            }
            else if (taken.Contains(row.RowNumber))
            {
                skipped.Add(Skipped(row, UploadColumns.RollNo, DraftChecks.DuplicateMessage(exams[row.ExamId], row.RollNo)));
            }
            else
            {
                var draft = Draft(upload, row, institution, now);
                drafts.Add(draft);
                entries.Add(new AuditEntry(
                    AuditActions.Create,
                    AuditEntities.Certificate,
                    draft.Id.ToString(),
                    new { exam = exams[row.ExamId].DisplayName, rollNo = draft.RollNo, bulkUploadId = upload.Id, rowNumber = row.RowNumber },
                    ActorId: upload.UploadedById));
            }
        }

        return (drafts, entries, skipped);
    }

    private Certificate Draft(BulkUpload upload, BulkUploadRow row, InstitutionItem institution, DateTimeOffset now)
    {
        var draft = new Certificate
        {
            Id = Guid.NewGuid(),
            RollNo = "",
            RegistrationNo = "",
            StudentName = "",
            FatherName = "",
            MotherName = "",
            Status = CertificateStatus.Draft,
            CreatedById = upload.UploadedById,
            CreatedAt = now,
        };
        mapper.Map(row, draft);
        draft.InstitutionId = institution.Id;
        return draft;
    }

    private static BulkUploadRowError Skipped(BulkUploadRow row, string column, string message) =>
        new() { BulkUploadId = row.BulkUploadId, RowNumber = row.RowNumber, ColumnName = column, Message = message };
}
