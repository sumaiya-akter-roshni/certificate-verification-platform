# 9. Administration (Super Admin)

Staff accounts, exams and institutes. The account postman@certverify.test is used again in every run and is switched off at the end.

## Dashboard numbers

```http
GET /api/v1/dashboard/summary
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Certificates by status, the public checks of the last 7 days, and ledger health. Any staff role.

**Example answer:** 200 OK

```json
{
  "certificates": {
    "draft": 1,
    "pendingApproval": 0,
    "issued": 3,
    "revoked": 1
  },
  "verifications": {
    "authentic": 4,
    "revoked": 1,
    "tampered": 0,
    "invalid": 2
  },
  "recentVerifications": [
    {
      "verifiedAt": "2026-12-22T04:12:00+00:00",
      "result": "Revoked",
      "method": "CertificateNo",
      "certificateNo": "DEB-2026-0000001"
    }
  ],
  "ledger": {
    "status": "Healthy",
    "checkedAt": "2026-12-22T04:11:00+00:00"
  }
}
```

**What the Postman test checks**

- Status is 200
- Counts issued and revoked certificates

## Add an exam year

```http
POST /api/v1/exams
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

`type`: SSC or HSC.

**Request body**

```json
{
  "type": "HSC",
  "year": 2000
}
```

**Example answer:** 201 Created

```json
{
  "id": "7d4c9b1e-51f5-4c3a-bb7e-2f5a7c1d9e01",
  "type": "HSC",
  "year": 2000,
  "displayName": "HSC 2000"
}
```

**What the Postman test checks**

- Status is 201, or 409 when an earlier run made it

## Add an institute

```http
POST /api/v1/institutions
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

The name and EIIN never change afterwards, because they are part of what is signed.

**Request body**

```json
{
  "eiin": "999001",
  "name": "Postman College",
  "district": "Dhaka"
}
```

**Example answer:** 201 Created

```json
{
  "id": "0c6d1f4a-7c2b-4ad5-9d6e-8b3f5a7c9e02",
  "eiin": "999001",
  "name": "Postman College",
  "district": "Dhaka",
  "isActive": true
}
```

**What the Postman test checks**

- Status is 201, or 409 when an earlier run made it

## Close an institute or open it again

```http
PATCH /api/v1/institutions/{{institutionId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

A closed institute is not offered for new drafts. Its certificates stay valid.

**Request body**

```json
{
  "isActive": true
}
```

**Example answer:** 200 OK

```json
{
  "id": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a01",
  "eiin": "100001",
  "name": "Sample Govt. High School",
  "district": "Dhaka",
  "isActive": true
}
```

**What the Postman test checks**

- Status is 200
- It is open

## Invite a person

```http
POST /api/v1/users
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

The answer holds a token that sets the password, once. The staff page makes a link of it: `/staff/invite/#token`.

**Request body**

```json
{
  "fullName": "Postman Person",
  "email": "postman@certverify.test",
  "roles": [
    "Auditor"
  ]
}
```

**Example answer:** 201 Created

```json
{
  "id": "3f0b7c52-6f0e-4f0a-9b1f-6a4f2f1c9d10",
  "inviteToken": "eyJhbGciOi…",
  "expiresAt": "2026-12-25T04:10:00+00:00"
}
```

**What the Postman test checks**

- Status is 201, or 409 when an earlier run made it

## List staff

```http
GET /api/v1/users?page=1&pageSize=100
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

By name. `state`: Invited, Active or Off.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "id": "3f0b7c52-6f0e-4f0a-9b1f-6a4f2f1c9d10",
      "fullName": "Postman Person",
      "email": "postman@certverify.test",
      "roles": [
        "Auditor"
      ],
      "state": "Invited",
      "createdAt": "2026-12-22T04:10:00+00:00",
      "lastLoginAt": null
    }
  ],
  "page": 1,
  "pageSize": 100,
  "totalCount": 1
}
```

**What the Postman test checks**

- Status is 200
- The invited person is in the list

## Change the roles and switch the account on

```http
PATCH /api/v1/users/{{staffId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

Send `roles`, `isActive` or both. It counts at the next request of that person.

**Request body**

```json
{
  "roles": [
    "Auditor"
  ],
  "isActive": true
}
```

**Example answer:** 200 OK

```json
{
  "id": "3f0b7c52-6f0e-4f0a-9b1f-6a4f2f1c9d10",
  "fullName": "Postman Person",
  "email": "postman@certverify.test",
  "roles": [
    "Auditor"
  ],
  "state": "Invited",
  "createdAt": "2026-12-22T04:10:00+00:00",
  "lastLoginAt": null
}
```

**What the Postman test checks**

- Status is 200
- The account is on

## Invite again

```http
POST /api/v1/users/{{staffId}}/invite
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

For a lost password or phone. The old password, the 2FA key and every session end.

**Example answer:** 200 OK

```json
{
  "id": "3f0b7c52-6f0e-4f0a-9b1f-6a4f2f1c9d10",
  "inviteToken": "eyJhbGciOi…",
  "expiresAt": "2026-12-25T04:10:00+00:00"
}
```

**What the Postman test checks**

- Status is 200

## Accept the invitation

```http
POST /api/v1/auth/invite/accept
```

**Login:** No login

No login. The invited person sets the password, then logs in and sets up 2FA. The password of this request is random and not kept.

**Request body**

```json
{
  "token": "{{inviteToken}}",
  "password": "{{newPassword}}"
}
```

**Example answer:** 204 No Content

**What the Postman test checks**

- Status is 204

## Accept it twice

```http
POST /api/v1/auth/invite/accept
```

**Login:** No login

An invitation works once.

**Request body**

```json
{
  "token": "{{inviteToken}}",
  "password": "Aa1-{{$guid}}"
}
```

**Example answer:** 401 Unauthorized

```json
{
  "type": "https://verify.example/errors/invite-invalid",
  "title": "This invitation was used already or is too old. Ask a Super Admin for a new one.",
  "status": 401
}
```

**What the Postman test checks**

- Status is 401
- Error type is invite-invalid

## Switch the account off

```http
PATCH /api/v1/users/{{staffId}}
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

That person is out at once.

**Request body**

```json
{
  "isActive": false
}
```

**Example answer:** 200 OK

```json
{
  "id": "3f0b7c52-6f0e-4f0a-9b1f-6a4f2f1c9d10",
  "fullName": "Postman Person",
  "email": "postman@certverify.test",
  "roles": [
    "Auditor"
  ],
  "state": "Off",
  "createdAt": "2026-12-22T04:10:00+00:00",
  "lastLoginAt": null
}
```

**What the Postman test checks**

- Status is 200
- The account is off

## List the signing keys

```http
GET /api/v1/signing-keys
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

Every key of the Board, newest first, and the key this server holds (`serverKey`). `isTrusted: false` means its certificates would show Tampered. The private key is never shown.

**Example answer:** 200 OK

```json
{
  "keys": [
    {
      "kid": "deb-2026-01",
      "algorithm": "ES256",
      "status": "Active",
      "createdAt": "2026-01-01T00:00:00+00:00",
      "retiredAt": null,
      "certificatesSigned": 21400,
      "isTrusted": true
    }
  ],
  "serverKey": {
    "kid": "deb-2026-01",
    "fingerprint": "3f1c…",
    "status": "Active"
  }
}
```

**What the Postman test checks**

- Status is 200
- This server\
- Every key says whether this server trusts it
- No private part is sent

## Rotate in the key that is active already

```http
POST /api/v1/signing-keys/rotate
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

A rotation makes the key this server holds the active key; type its key ID again. Here it is active already, so the API refuses. After a real key change (docs/RUNBOOK.md section 6) the answer is 200 with the new list.

**Request body**

```json
{
  "kid": "{{serverKid}}"
}
```

**Example answer:** 409 Conflict

```json
{
  "type": "https://verify.example/errors/already-active",
  "title": "Key deb-2026-01 is the active key already.",
  "status": 409
}
```

**What the Postman test checks**

- Status is 409
- The key is active already
