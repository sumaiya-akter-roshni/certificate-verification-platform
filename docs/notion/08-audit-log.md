# 8. Audit log



## Newest entries

```http
GET /api/v1/audit-logs?page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Auditor or Super Admin. Who did what, newest first. The log can only be read: there is no request that changes it.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "id": 42,
      "occurredAt": "2026-12-22T04:12:09.4410752+00:00",
      "userId": "0e7c4f7b-7d5a-4f42-9a11-5c2f1f3f8a10",
      "userName": "Demo Approver",
      "userEmail": "approver@certverify.test",
      "action": "Revoke",
      "entityType": "Certificate",
      "entityId": "ac2c4a73-ae7f-4cc2-b6ad-0b0324266f86",
      "certificateNo": "DEB-2026-0000001",
      "details": {
        "certificateNo": "DEB-2026-0000001",
        "reason": "Issued to the wrong student",
        "ledgerSequence": 2
      },
      "ipAddress": "203.0.113.7"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

**What the Postman test checks**

- Status is 200
- Has entries

## Filter by certificate

```http
GET /api/v1/audit-logs?certificateNo={{certificateNo}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Everything done to one certificate.

**What the Postman test checks**

- Status is 200
- Only this certificate

## Filter by person, action and days

```http
GET /api/v1/audit-logs?user={{approverEmail}}&action=Revoke&from=2026-01-01&to=2099-12-31
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

`user` is part of a name or email. `from` and `to` are days in Bangladesh time. All filters can be used together.

**What the Postman test checks**

- Status is 200
- Only revocations

## Export as CSV

```http
GET /api/v1/audit-logs.csv?certificateNo={{certificateNo}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

The same filters, as a file for a spreadsheet. The export itself is written to the log.

**What the Postman test checks**

- Status is 200
- Is a CSV file

## An action that does not exist

```http
GET /api/v1/audit-logs?action=Nonsense
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

A wrong filter is refused, so that a spelling mistake does not look like an empty log.

**What the Postman test checks**

- Status is 422
