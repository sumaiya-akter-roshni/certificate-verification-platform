# 7. Ledger

Checks that nobody changed the history of issued certificates.

## Check the ledger now

```http
POST /api/v1/ledger/check
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Super Admin**

Super Admin.

**Example answer:** 200 OK

```json
{
  "status": "Healthy",
  "checkedAt": "2026-12-21T16:13:12.9124147+00:00",
  "entriesChecked": 1,
  "brokenSequence": null,
  "problem": null
}
```

**What the Postman test checks**

- Status is 200
- Is healthy

## Result of the last check

```http
GET /api/v1/ledger/health
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Auditor.

**Example answer:** 200 OK

```json
{
  "status": "Healthy",
  "checkedAt": "2026-12-21T16:13:12.912414+00:00",
  "entriesChecked": 1,
  "brokenSequence": null,
  "problem": null
}
```

**What the Postman test checks**

- Status is 200
- Is healthy

## The end of the ledger

```http
GET /api/v1/public/ledger/head
```

**Login:** No login

Anyone. The last entry of the last healthy check. Keep a copy outside the database: if this entry ever has another hash, someone rewrote the ledger.

**Example answer:** 200 OK

```json
{
  "checkedAt": "2026-12-21T20:00:04.1093714+00:00",
  "sequence": 2,
  "entryHash": "936972f0a1b24e8f6d7c5b3a291807f6e5d4c3b2a19080f7e6d5c4b3a2918070"
}
```

**What the Postman test checks**

- Status is 200
- Has a hash

## Daily ledger roots

```http
GET /api/v1/public/ledger/roots
```

**Login:** No login

Anyone. The Merkle root of each finished day (Bangladesh time), newest first, 20 a page (`?page=2`). A root is made after the nightly check, from the entry hashes FirstSequence to LastSequence in order: pairs are hashed with SHA-256, and a last hash without a partner is paired with itself. Today's entries get their root after the next night.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "day": "2026-12-22",
      "rootHash": "5d2c9f1e0b7a6d4c3b2a1908f7e6d5c4b3a29180f7e6d5c4b3a2918070f6e5d4",
      "firstSequence": 3,
      "lastSequence": 5,
      "entryCount": 3
    },
    {
      "day": "2026-12-21",
      "rootHash": "a8f3e2d1c0b9a8f7e6d5c4b3a2918070f6e5d4c3b2a19080f7e6d5c4b3a29180",
      "firstSequence": 1,
      "lastSequence": 2,
      "entryCount": 2
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 2
}
```

**What the Postman test checks**

- Status is 200
- Is a page of days
- Every root is a hash of its days entries

## One ledger entry

```http
GET /api/v1/public/ledger/entries/{{ledgerSequence}}
```

**Login:** No login

Anyone. The hash of one entry, to compare with the saved copy.

**Example answer:** 200 OK

```json
{
  "sequence": 2,
  "entryHash": "936972f0a1b24e8f6d7c5b3a291807f6e5d4c3b2a19080f7e6d5c4b3a2918070"
}
```

**What the Postman test checks**

- Status is 200
- Same hash as in the copy
