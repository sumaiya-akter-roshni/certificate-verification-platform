# 3. Issue a certificate

The main flow: the Issuer makes a draft, and the Approver, another person, signs it. Run "2. Master data" first.

## Create a draft

```http
POST /api/v1/certificates
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. The `ETag` header of the answer is the version, needed to edit the draft.

**Request body**

```json
{
  "examId": "{{examId}}",
  "institutionId": "{{institutionId}}",
  "rollNo": "{{rollNo}}",
  "registrationNo": "{{registrationNo}}",
  "studentGroup": "Science",
  "gpa": 5,
  "studentName": "Example Student",
  "fatherName": "Example Father",
  "motherName": "Example Mother",
  "dateOfBirth": "2009-01-15"
}
```

**Example answer:** 201 Created

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "status": "Draft"
}
```

**What the Postman test checks**

- Status is 201
- Is a draft

## Get one certificate

```http
GET /api/v1/certificates/{{certificateId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Any staff role. Saves the `ETag` for the edit.

**Example answer:** 200 OK

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "certificateNo": null,
  "status": "Draft",
  "examId": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b05",
  "examName": "SSC 2026",
  "institutionId": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a03",
  "institutionName": "Sample Girls' School and College",
  "eiin": "100003",
  "rollNo": "869590855",
  "registrationNo": "1797869590855",
  "studentGroup": "Science",
  "gpa": 5,
  "studentName": "Example Student",
  "fatherName": "Example Father",
  "motherName": "Example Mother",
  "dateOfBirth": "2009-01-15",
  "rejectionReason": null,
  "createdById": "01a29960-c23e-7ccc-9bb5-ef1dd163cf61",
  "createdByName": "Demo Issuer",
  "createdAt": "2026-12-21T16:13:10.959028+00:00",
  "updatedAt": null,
  "submittedAt": null,
  "issuedAt": null,
  "approvedByName": null,
  "keyId": null,
  "version": 762
}
```

**What the Postman test checks**

- Status is 200
- Has a version

## Edit the draft

```http
PUT /api/v1/certificates/{{certificateId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer, own draft only. Send the `ETag` in `If-Match`, so nobody overwrites a newer version.

**Headers:** `If-Match: {{etag}}`

**Request body**

```json
{
  "examId": "{{examId}}",
  "institutionId": "{{institutionId}}",
  "rollNo": "{{rollNo}}",
  "registrationNo": "{{registrationNo}}",
  "studentGroup": "Science",
  "gpa": 4.89,
  "studentName": "Example Student",
  "fatherName": "Example Father",
  "motherName": "Example Mother",
  "dateOfBirth": "2009-01-15"
}
```

**Example answer:** 200 OK

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "status": "Draft"
}
```

**What the Postman test checks**

- Status is 200

## Submit for approval

```http
POST /api/v1/certificates/{{certificateId}}/submit
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. After this the draft cannot be edited.

**Example answer:** 200 OK

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "status": "PendingApproval"
}
```

**What the Postman test checks**

- Status is 200
- Waits for approval

## List certificates waiting for approval

```http
GET /api/v1/certificates?status=PendingApproval&page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Any staff role. `status`: Draft, PendingApproval, Issued or Revoked; leave it out for all.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
      "certificateNo": null,
      "status": "PendingApproval",
      "examName": "SSC 2026",
      "rollNo": "869590855",
      "studentName": "Example Student",
      "institutionName": "Sample Girls' School and College",
      "gpa": 4.89,
      "createdById": "01a29960-c23e-7ccc-9bb5-ef1dd163cf61",
      "createdByName": "Demo Issuer",
      "createdAt": "2026-12-21T16:13:10.959028+00:00",
      "submittedAt": "2026-12-21T16:13:11.261413+00:00"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

**What the Postman test checks**

- Status is 200
- Has the new certificate

## Approve and sign

```http
POST /api/v1/certificates/{{certificateId}}/approve
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver, never the person who made the draft. Signs the certificate (ES256) and adds it to the ledger.

**Example answer:** 200 OK

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "status": "Issued",
  "certificateNo": "DEB-2026-0000001",
  "issuedAt": "2026-12-21T16:13:11.5892479+00:00",
  "keyId": "deb-2026-12",
  "ledgerSequence": 1
}
```

**What the Postman test checks**

- Status is 200
- Is issued

## Search and filter

```http
GET /api/v1/certificates?search={{certificateNo}}&status=Issued&page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

`search`: part of the number or name, or the start of the roll or registration number. More filters: `examId`, `year`, `institutionId`.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
      "certificateNo": "DEB-2026-0000001",
      "status": "Issued",
      "examName": "SSC 2026",
      "rollNo": "869590855",
      "studentName": "Example Student",
      "institutionName": "Sample Girls' School and College",
      "gpa": 4.89,
      "createdById": "01a29960-c23e-7ccc-9bb5-ef1dd163cf61",
      "createdByName": "Demo Issuer",
      "createdAt": "2026-12-21T16:13:10.959028+00:00",
      "submittedAt": "2026-12-21T16:13:11.261413+00:00"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

**What the Postman test checks**

- Status is 200
- Finds exactly this certificate

## Download the QR image

```http
GET /api/v1/certificates/{{certificateId}}/qr.png?size=600
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer or Approver. `size`: 300 to 2000 pixels.

**What the Postman test checks**

- Status is 200
- Is a PNG

## Download the certificate PDF

```http
GET /api/v1/certificates/{{certificateId}}/certificate.pdf
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer or Approver. In Postman use "Save response to file".

**What the Postman test checks**

- Status is 200
- Is a PDF

## Download the bulk upload template

```http
GET /api/v1/bulk-uploads/template
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. An empty sheet with one column for each field, and a help sheet. In Postman use "Save response to file".

**What the Postman test checks**

- Status is 200
- Is an Excel file

## Upload a CSV file

```http
POST /api/v1/bulk-uploads?fileName=results.csv
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. The file is the whole body: a CSV text, as here, or an .xlsx workbook (in Postman: Body, binary). Its name goes in fileName. Every row is checked like a draft typed by hand. The second row has a GPA above 5.00 on purpose.

**Request body**

```json
ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,GPA,StudentName,FatherName,MotherName,DateOfBirth
{{examType}},{{examYear}},{{institutionEiin}},{{bulkRollNo}},2122334455,Science,4.83,Example Student,Example Father,Example Mother,2009-01-15
{{examType}},{{examYear}},{{institutionEiin}},{{bulkRollNo2}},2122334456,Science,5.50,Example Student,Example Father,Example Mother,2009-01-15

```

**What the Postman test checks**

- Status is 201
- Is checked and waits for the import
- One row is valid and one is wrong

## See the upload

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. The counts of one upload.

**What the Postman test checks**

- Status is 200
- Has both rows

## List the wrong rows of the upload

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}/errors?page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. One entry for each wrong cell, by row. The headings are row 1, as in Excel.

**What the Postman test checks**

- Status is 200
- Names the row and the column

## Preview the rows that can become drafts

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}/rows?page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. The valid rows with the names of their exam and institute.

**What the Postman test checks**

- Status is 200
- Shows the valid row

## List the uploads

```http
GET /api/v1/bulk-uploads?page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. Every upload, newest first.

**What the Postman test checks**

- Status is 200
- Newest first

## Import the valid rows

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/import
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer who uploaded the file. The valid rows become drafts in the background, 500 in each transaction; the answer comes at once. A row whose roll was saved, or whose institute was switched off, after the preview is skipped with its reason.

**What the Postman test checks**

- Status is 202
- Says where to follow it
- The import has started

## Follow the import

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. Asked again every half second until the import has ended: importedRows and skippedRows grow to validRows. The website shows them as a progress bar.

**What the Postman test checks**

- Status is 200
- The import has finished
- One draft is made; the wrong row is not

## Download the error report

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}/errors.csv
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer. Every reason by row and column, as a CSV file that Excel opens: those of the preview and those of the rows the import skipped.

**What the Postman test checks**

- Status is 200
- Is a CSV file
- Has the headings and the wrong GPA of row 3

## Send the drafts for approval

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/submit
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer who uploaded the file. Every draft of the finished import goes to the Approver queue at once, as Submit does for one draft.

**What the Postman test checks**

- Status is 200
- The one draft is sent

## List the batches waiting for approval

```http
GET /api/v1/bulk-uploads/batches?page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver. The uploads with certificates waiting for approval, newest first. ownRows counts the ones you created, which you may not approve.

**What the Postman test checks**

- Status is 200
- The batch waits with its one certificate

## Approve the whole batch

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/approve
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver, never the person who made the drafts. Every waiting certificate of the upload is approved in the background, one at a time, each numbered, signed and added to the ledger on its own. Certificates you created are left for another Approver and counted in skippedRows.

**What the Postman test checks**

- Status is 202
- Has started

## Follow the batch approval

```http
GET /api/v1/bulk-uploads/{{bulkUploadId}}/approval
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver. Asked again every half second until the approval has ended: approvedRows grows to totalRows.

**What the Postman test checks**

- Status is 200
- The approval has finished
- The certificate is approved

## View the rows of the batch

```http
GET /api/v1/certificates?bulkUploadId={{bulkUploadId}}&page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver. The certificates made from one upload, as the batch card's View rows shows them.

**What the Postman test checks**

- Status is 200
- Only the certificate of the batch, now issued
