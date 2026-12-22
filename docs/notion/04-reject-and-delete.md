# 4. Reject and delete

The Approver sends a draft back, and the Issuer deletes it. Uses its own draft.

## Create another draft

```http
POST /api/v1/certificates
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

**Request body**

```json
{
  "examId": "{{examId}}",
  "institutionId": "{{institutionId}}",
  "rollNo": "{{secondRollNo}}",
  "registrationNo": "{{secondRegistrationNo}}",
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
  "id": "679ffbf4-b620-4398-9d89-44366a2e51c8",
  "status": "Draft"
}
```

**What the Postman test checks**

- Status is 201

## Submit it

```http
POST /api/v1/certificates/{{secondCertificateId}}/submit
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

**Example answer:** 200 OK

```json
{
  "id": "679ffbf4-b620-4398-9d89-44366a2e51c8",
  "status": "PendingApproval"
}
```

**What the Postman test checks**

- Status is 200

## Reject with a reason

```http
POST /api/v1/certificates/{{secondCertificateId}}/reject
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver. The reason is required. The certificate becomes a draft again.

**Request body**

```json
{
  "reason": "The name does not match the exam record."
}
```

**Example answer:** 200 OK

```json
{
  "id": "679ffbf4-b620-4398-9d89-44366a2e51c8",
  "status": "Draft"
}
```

**What the Postman test checks**

- Status is 200
- Is a draft again

## Delete the draft

```http
DELETE /api/v1/certificates/{{secondCertificateId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Issuer, own draft only. An issued certificate can never be deleted.

**Example answer:** 204 No Content

**What the Postman test checks**

- Status is 204
