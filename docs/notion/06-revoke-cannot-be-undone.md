# 6. Revoke (cannot be undone)



## Wrong certificate number

```http
POST /api/v1/certificates/{{certificateId}}/revoke
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

The number typed as confirmation must be the number of this certificate. Nothing is changed.

**Request body**

```json
{
  "reason": "Issued to the wrong student",
  "confirmCertificateNo": "DEB-2026-9999999"
}
```

**Example answer:** 422 Unprocessable Entity

```json
{
  "type": "https://verify.example/errors/validation",
  "title": "Some fields are not valid.",
  "status": 422,
  "errors": {
    "confirmCertificateNo": [
      "Type the number of this certificate to confirm."
    ]
  }
}
```

**What the Postman test checks**

- Status is 422
- Says which field is wrong

## Revoke

```http
POST /api/v1/certificates/{{certificateId}}/revoke
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

Approver. Needs a reason and the certificate number as confirmation. Saves the revocation, a ledger entry and an audit entry together. It can never be undone.

**Request body**

```json
{
  "reason": "Issued to the wrong student",
  "confirmCertificateNo": "{{certificateNo}}"
}
```

**Example answer:** 200 OK

```json
{
  "id": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
  "status": "Revoked",
  "certificateNo": "DEB-2026-0000001",
  "revokedAt": "2026-12-22T04:12:09.4410752+00:00",
  "ledgerSequence": 2
}
```

**What the Postman test checks**

- Status is 200
- Is revoked

## Verify a revoked certificate

```http
POST /api/v1/public/verify/number
```

**Login:** No login

Anyone. Says Revoked with the date. The reason is never shown to the public.

**Request body**

```json
{
  "certificateNo": "{{certificateNo}}",
  "registrationNo": "{{registrationNo}}"
}
```

**What the Postman test checks**

- Status is 200
- Result is Revoked
- Has the date
- Never shows the reason

## Revoke twice

```http
POST /api/v1/certificates/{{certificateId}}/revoke
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Approver**

The certificate is already revoked.

**Request body**

```json
{
  "reason": "Issued to the wrong student",
  "confirmCertificateNo": "{{certificateNo}}"
}
```

**Example answer:** 409 Conflict

```json
{
  "type": "https://verify.example/errors/invalid-status",
  "title": "Certificate is Revoked, not Issued.",
  "status": 409
}
```

**What the Postman test checks**

- Status is 409

## History of the certificate

```http
GET /api/v1/certificates/{{certificateId}}/history
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Any staff member. Who did what to this certificate and when, oldest first. Private fields are named when they change, but their values are never shown.

**Example answer:** 200 OK

```json
[
  {
    "occurredAt": "2026-12-22T04:02:51.1093714+00:00",
    "userName": "Demo Issuer",
    "action": "Create",
    "details": {
      "exam": "SSC 2025",
      "rollNo": "104520"
    }
  },
  {
    "occurredAt": "2026-12-22T04:12:09.4410752+00:00",
    "userName": "Demo Approver",
    "action": "Revoke",
    "details": {
      "certificateNo": "DEB-2026-0000001",
      "reason": "Issued to the wrong student",
      "ledgerSequence": 2
    }
  }
]
```

**What the Postman test checks**

- Status is 200
- Starts with Create and ends with Revoke
