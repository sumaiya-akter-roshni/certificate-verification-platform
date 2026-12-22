# 10. Refused requests

Requests that must fail: the security and the validation rules. Run folders 2 and 3 first. Errors use Problem Details (RFC 9457).

## Wrong password

```http
POST /api/v1/auth/login
```

**Login:** No login

**Request body**

```json
{
  "email": "nobody@certverify.test",
  "password": "wrong"
}
```

**Example answer:** 401 Unauthorized

```json
{
  "type": "https://verify.example/errors/invalid-credentials",
  "title": "Email or password is wrong.",
  "status": 401,
  "traceId": "00-b4d99140dfe29be3b03e636edd8b0824-34abe43057c0db04-00"
}
```

**What the Postman test checks**

- Status is 401
- Error type is invalid-credentials

## No access token

```http
GET /api/v1/certificates
```

**Login:** No login

**Example answer:** 401 Unauthorized

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "Unauthorized",
  "status": 401,
  "traceId": "00-77eeecd7aaf24890299188f7b60c0b91-bdfd978bd257b0cf-00"
}
```

**What the Postman test checks**

- Status is 401

## Wrong role

```http
POST /api/v1/ledger/check
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Only a Super Admin may do this; the request uses the Issuer.

**Example answer:** 403 Forbidden

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403,
  "traceId": "00-a6045797e642efeb2b07c5efee9409f0-70bdbb794554d05d-00"
}
```

**What the Postman test checks**

- Status is 403

## Wrong role reads the audit log

```http
GET /api/v1/audit-logs
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

An Issuer may not read the audit log.

**What the Postman test checks**

- Status is 403

## Wrong role revokes

```http
POST /api/v1/certificates/{{certificateId}}/revoke
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

An Issuer may not revoke.

**Request body**

```json
{
  "reason": "Issued to the wrong student",
  "confirmCertificateNo": "{{certificateNo}}"
}
```

**What the Postman test checks**

- Status is 403

## Wrong role lists staff

```http
GET /api/v1/users
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Only a Super Admin sees the accounts.

**Example answer:** 403 Forbidden

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403
}
```

**What the Postman test checks**

- Status is 403

## Wrong fields

```http
POST /api/v1/certificates
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

One message for each wrong field.

**Request body**

```json
{
  "examId": "{{examId}}",
  "institutionId": "{{institutionId}}",
  "rollNo": "12A",
  "registrationNo": "{{registrationNo}}",
  "studentGroup": "Science",
  "gpa": 5.5,
  "studentName": "",
  "fatherName": "Example Father",
  "motherName": "Example Mother",
  "dateOfBirth": "2009-01-15"
}
```

**Example answer:** 422 Unprocessable Entity

```json
{
  "type": "https://verify.example/errors/validation",
  "title": "Some fields are not valid.",
  "status": 422,
  "errors": {
    "rollNo": [
      "Roll number has digits only (up to 20)."
    ],
    "gpa": [
      "GPA must be between 0.00 and 5.00."
    ],
    "studentName": [
      "Enter the student's name."
    ]
  },
  "traceId": "00-5acf390b5be428ac35a579a675a46d31-233c493a6c017e46-00"
}
```

**What the Postman test checks**

- Status is 422
- Names every wrong field

## The same roll number twice

```http
POST /api/v1/certificates
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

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

**Example answer:** 409 Conflict

```json
{
  "type": "https://verify.example/errors/duplicate-roll",
  "title": "SSC 2026 roll 869590855 already exists.",
  "status": 409,
  "traceId": "00-d80e30064002b5b64f27eb2471c5c3e2-aa6424c0c0c9e297-00"
}
```

**What the Postman test checks**

- Status is 409
- Error type is duplicate-roll

## Edit without If-Match

```http
PUT /api/v1/certificates/{{certificateId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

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

**Example answer:** 428 Precondition Required

```json
{
  "type": "https://verify.example/errors/if-match-required",
  "title": "Send the ETag you received in an If-Match header.",
  "status": 428,
  "traceId": "00-96d30cbfaeb5e04d74686498d2027eaa-c16836445c02e4b1-00"
}
```

**What the Postman test checks**

- Status is 428
- Error type is if-match-required

## Approve twice

```http
POST /api/v1/certificates/{{certificateId}}/approve
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

**Example answer:** 409 Conflict

```json
{
  "type": "https://verify.example/errors/invalid-status",
  "title": "Certificate is Issued, not PendingApproval.",
  "status": 409,
  "traceId": "00-4ee92dc35a023e3dcb361f0475555864-38718d01c4c23ac4-00"
}
```

**What the Postman test checks**

- Status is 409
- Error type is invalid-status

## Delete an issued certificate

```http
DELETE /api/v1/certificates/{{certificateId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

**Example answer:** 409 Conflict

```json
{
  "type": "https://verify.example/errors/invalid-status",
  "title": "Certificate is Issued, not Draft.",
  "status": 409,
  "traceId": "00-9f60542b8c8363576bc5a630a0c2a717-d4757b9cf313aba1-00"
}
```

**What the Postman test checks**

- Status is 409
- Error type is invalid-status

## Wrong role uploads a file

```http
POST /api/v1/bulk-uploads?fileName=results.csv
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

An Approver may not upload files.

**Request body**

```json
ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,GPA,StudentName,FatherName,MotherName,DateOfBirth
{{examType}},{{examYear}},{{institutionEiin}},{{bulkRollNo}},2122334455,Science,4.83,Example Student,Example Father,Example Mother,2009-01-15

```

**What the Postman test checks**

- Status is 403

## A file without the GPA column

```http
POST /api/v1/bulk-uploads?fileName=results.csv
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

A missing column refuses the whole file, and nothing is saved.

**Request body**

```json
ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,StudentName,FatherName,MotherName,DateOfBirth
{{examType}},{{examYear}},{{institutionEiin}},{{bulkRollNo}},2122334455,Science,Example Student,Example Father,Example Mother,2009-01-15

```

**What the Postman test checks**

- Status is 422
- Names the missing column

## Import a file twice

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/import
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

The import of a file runs once; its drafts exist already.

**What the Postman test checks**

- Status is 409
- Says why

## Wrong role approves a batch

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/approve
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

An Issuer may send drafts but never approve them, one at a time or all at once.

**What the Postman test checks**

- Status is 403

## Approve a batch with nothing waiting

```http
POST /api/v1/bulk-uploads/{{bulkUploadId}}/approve
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Every certificate of the batch is issued already, so there is nothing to approve.

**What the Postman test checks**

- Status is 409
- Says why

## Wrong role lists the signing keys

```http
GET /api/v1/signing-keys
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Only a Super Admin sees the keys.

**What the Postman test checks**

- Status is 403
