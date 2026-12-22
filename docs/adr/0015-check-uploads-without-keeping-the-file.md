# ADR-0015: Check an upload as it arrives, keep its rows, not the file

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and built for the upload and preview (US-12). The import (US-13) builds on it: [ADR-0016](0016-import-in-a-background-service-inside-the-api.md)
**Deciders:** project team

## Context

An Issuer uploads an Excel or CSV file of up to 10,000 students (NFR-PERF-02) and wants to see every mistake before anything becomes a draft. The first design kept the file on disk (`BulkUploads.StoragePath`) and read it again for the preview and the import.

The demo host, MonsterASP.NET's free plan ([ADR-0011](0011-host-demo-on-monsterasp.md)), gives the app 256 MB of memory and a small disk, and the site can be moved or restarted. The pages are sent by Vercel, which passes API calls on ([ADR-0014](0014-pages-on-vercel.md)). The database runs one command per row ([`CertVerifyDbContext`](../../src/CertVerify.Infrastructure/Persistence/CertVerifyDbContext.cs)), which would take thousands of round trips for one file.

## Decision

- The file is the whole request body of `POST /api/v1/bulk-uploads?fileName=…` (no form), read into memory with a limit of 10 MB, and checked at once.
- The file is not kept. `FileHash` (SHA-256) records which file it was. `StoragePath` is dropped.
- The rows that pass every check go to a new table `BulkUploadRows`, and the reason for each wrong cell to `BulkUploadRowErrors`. Both are written with one SQL bulk copy each (`SqlBulkCopy` with `CHECK_CONSTRAINTS`, so the API's database user needs only `INSERT`), in the transaction of the upload and its audit entry.
- The import will make drafts from `BulkUploadRows`, so it does not read the file again.
- Limits protect the 256 MB: two files checked at once, 30 uploads per person an hour, 50 columns, 1,000 characters a cell, 24 MB unpacked for a workbook, and 10,000 stored reasons.
- The shape of the file is checked before ExcelDataReader reads it, because ExcelDataReader builds a whole cell, tag or list of rows first: in a review, one quoted CSV cell of 10 MB cost it 363 MB and a file of blank lines 6.4 GB. `CsvShape` follows a CSV file once with ExcelDataReader's own quote rules and gives it the separator it found; `WorkbookParts` refuses any XML stretch over 64 KB and any part that is not UTF-8. Both refuse those files in milliseconds.

## Alternatives considered

### Keep the file and read it again (the first design)
- **Pros:** the original file can be downloaded later.
- **Cons:** a folder to back up and protect, personal data of students in one more place, and a file that may be gone after the host moves the site.
- **Why not:** the preview and the import need the checked rows, not the file.

### `multipart/form-data` with `IFormFile`
- **Pros:** the usual way for a browser form.
- **Cons:** ASP.NET buffers large forms to disk, and a form needs an antiforgery check or an exception for it. Postman needs a form too.
- **Why not:** a raw body is simpler to send, to limit and to test. GitHub's API takes release files the same way.

### Store the rows with EF Core
- **Pros:** no second way to write.
- **Cons:** one command per row: 10,000 round trips for one file.
- **Why not:** too slow for NFR-PERF-02.

## Consequences

**Easier**
- No file storage, nothing to clean up on disk, and one place for the data: the database backup.
- The preview pages through checked rows with ordinary queries.

**Harder**
- A row of the file cannot be checked again later, only uploaded again.
- The bulk copy writes past EF Core: the column names in `BulkUploadRepository` must follow the model.
- `CsvShape` copies the CSV rules of ExcelDataReader 3.9 (tested in `UploadFileReaderTests`). After an update of ExcelDataReader, run those tests first.

**Risks**
- Uploads that are never imported stay in the database until a clean-up job exists (not built with US-13 either).
- A workbook with a long note or comment (over 64 KB), or saved in UTF-16, is refused, although no real upload has one.
- Vercel's limit for a body that it passes on is not documented. Real files are small (10,000 rows are about 1 to 3 MB), but a file near 10 MB must be tried on the real site.
