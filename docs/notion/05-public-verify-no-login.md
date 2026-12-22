# 5. Public verify (no login)

What anybody can check. Shows public fields only, never the date of birth or the parents' names. 30 requests a minute.

## Verify by certificate and registration number

```http
POST /api/v1/public/verify/number
```

**Login:** No login

Both numbers are printed on the certificate. Certificate numbers are given in order, so a number alone would let anyone read all certificates one after the other.

**Request body**

```json
{
  "certificateNo": "{{certificateNo}}",
  "registrationNo": "{{registrationNo}}"
}
```

**Example answer:** 200 OK

```json
{
  "result": "Authentic",
  "checkedAt": "2026-12-21T16:13:12.4527704+00:00",
  "certificate": {
    "certificateNo": "DEB-2026-0000001",
    "studentName": "Example Student",
    "exam": "SSC",
    "year": 2026,
    "group": "Science",
    "institute": "Sample Girls' School and College",
    "eiin": "100003",
    "gpa": 4.89,
    "issuedAt": "2026-12-21"
  },
  "keyId": "deb-2026-12"
}
```

**What the Postman test checks**

- Status is 200
- Is authentic
- Shows no private data

## Verify by exam, roll and registration number

```http
POST /api/v1/public/verify/search
```

**Login:** No login

A POST, so the registration number is not written in server logs.

**Request body**

```json
{
  "examType": "{{examType}}",
  "year": {{examYear}},
  "rollNo": "{{rollNo}}",
  "registrationNo": "{{registrationNo}}"
}
```

**Example answer:** 200 OK

```json
{
  "result": "Authentic",
  "checkedAt": "2026-12-21T16:13:12.5907611+00:00",
  "certificate": {
    "certificateNo": "DEB-2026-0000001",
    "studentName": "Example Student",
    "exam": "SSC",
    "year": 2026,
    "group": "Science",
    "institute": "Sample Girls' School and College",
    "eiin": "100003",
    "gpa": 4.89,
    "issuedAt": "2026-12-21"
  },
  "keyId": "deb-2026-12"
}
```

**What the Postman test checks**

- Status is 200
- Is authentic

## Verify by the token in the QR link

```http
GET /api/v1/public/verify/{{qrToken}}
```

**Login:** No login

The QR holds a link: `https://.../v/{token}#{signed data}`. Fill `qrText` with a scanned link to see Authentic; without it the answer is Invalid.

**Example answer:** 200 OK

```json
{
  "result": "Authentic",
  "checkedAt": "2026-12-21T16:13:41.9711474+00:00",
  "certificate": {
    "certificateNo": "DEB-2026-0000001",
    "studentName": "Example Student",
    "exam": "SSC",
    "year": 2026,
    "group": "Science",
    "institute": "Sample Girls' School and College",
    "eiin": "100003",
    "gpa": 4.89,
    "issuedAt": "2026-12-21"
  },
  "keyId": "deb-2026-12"
}
```

**What the Postman test checks**

- Status is 200
- Has the right result

## Verify by the text inside the QR

```http
POST /api/v1/public/verify/qr
```

**Login:** No login

For the mobile app. Checks the signature of the scanned text. `channel`: Web or Mobile.

**Request body**

```json
{
  "payload": "{{qrPayload}}",
  "channel": "Mobile"
}
```

**Example answer:** 200 OK

```json
{
  "result": "Authentic",
  "checkedAt": "2026-12-21T16:13:42.017819+00:00",
  "certificate": {
    "certificateNo": "DEB-2026-0000001",
    "studentName": "Example Student",
    "exam": "SSC",
    "year": 2026,
    "group": "Science",
    "institute": "Sample Girls' School and College",
    "eiin": "100003",
    "gpa": 4.89,
    "issuedAt": "2026-12-21"
  },
  "keyId": "deb-2026-12"
}
```

**What the Postman test checks**

- Status is 200
- Has the right result

## A number that does not exist

```http
POST /api/v1/public/verify/number
```

**Login:** No login

**Request body**

```json
{
  "certificateNo": "DEB-2026-9999999",
  "registrationNo": "{{registrationNo}}"
}
```

**Example answer:** 200 OK

```json
{
  "result": "Invalid",
  "checkedAt": "2026-12-21T16:13:12.7165867+00:00"
}
```

**What the Postman test checks**

- Status is 200
- Is invalid

## A right number with a wrong registration number

```http
POST /api/v1/public/verify/number
```

**Login:** No login

The same answer as for a number that does not exist, so nobody learns which certificates there are.

**Request body**

```json
{
  "certificateNo": "{{certificateNo}}",
  "registrationNo": "9999999999"
}
```

**Example answer:** 200 OK

```json
{
  "result": "Invalid",
  "checkedAt": "2026-12-21T16:13:12.7165867+00:00"
}
```

**What the Postman test checks**

- Status is 200
- Is invalid

## The Board's public keys

```http
GET /.well-known/certificate-keys
```

**Login:** No login

The public keys of the Board as a JWK Set. With them anyone can check the signature in a QR code without asking this API.

**Example answer:** 200 OK

```json
{
  "keys": [
    {
      "kid": "deb-2026-12",
      "kty": "EC",
      "crv": "P-256",
      "use": "sig",
      "alg": "ES256",
      "x": "f83OJ3D2xF1Bg8vub9tLe1gHMzV76e8Tus9uPHvRVEU",
      "y": "x_FEzRu9m36HLN_tue659LNpXW6pCyStikYjKIWI5a0"
    }
  ]
}
```

**What the Postman test checks**

- Status is 200
- Has a key and no private part
