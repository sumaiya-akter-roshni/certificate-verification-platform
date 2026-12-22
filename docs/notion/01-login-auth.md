# 1. Login (Auth)

The login step by step, with the Auditor account. The other folders log in by themselves, so you can also start there.

## Login with email and password

```http
POST /api/v1/auth/login
```

**Login:** No login

Step 1. Gives `setupToken` at the first login of an account, and `challengeToken` at every later one. Wrong password 5 times: locked for 15 minutes.

**Request body**

```json
{
  "email": "{{auditorEmail}}",
  "password": "{{demoPassword}}"
}
```

**Example answer:** 200 OK

```json
{
  "requiresTwoFactor": false,
  "challengeToken": null,
  "requiresTwoFactorSetup": true,
  "setupToken": "...",
  "expiresIn": 300
}
```

**What the Postman test checks**

- Status is 200
- Asks for the second step

## First login: get the authenticator key

```http
POST /api/v1/auth/2fa/setup
```

**Login:** No login

First login only. The key is saved in `auditorTotpKey`. Add it to an authenticator app if you also want to sign in on the admin portal.

**Request body**

```json
{
  "setupToken": "{{setupToken}}"
}
```

**Example answer:** 200 OK

```json
{
  "sharedKey": "...",
  "authenticatorUri": "..."
}
```

**What the Postman test checks**

- Status is 200

## First login: turn on 2FA

```http
POST /api/v1/auth/2fa/enable
```

**Login:** No login

First login only. Confirms the first code and logs in.

**Request body**

```json
{
  "setupToken": "{{setupToken}}",
  "code": "{{code}}"
}
```

**Example answer:** 200 OK

```json
{
  "accessToken": "...",
  "expiresIn": 900
}
```

**What the Postman test checks**

- Status is 200
- Gives an access token and a refresh cookie

## Login with the 6-digit code

```http
POST /api/v1/auth/2fa
```

**Login:** No login

Step 2. Gives the access token (15 minutes) and sets the refresh cookie.

**Request body**

```json
{
  "challengeToken": "{{challengeToken}}",
  "code": "{{code}}"
}
```

**Example answer:** 200 OK

```json
{
  "accessToken": "...",
  "expiresIn": 900
}
```

**What the Postman test checks**

- Status is 200
- Gives an access token and a refresh cookie

## Who is logged in

```http
GET /api/v1/me
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Auditor**

Any staff role.

**Example answer:** 200 OK

```json
{
  "id": "01a29960-c312-7acd-9c09-c4862f6f8c66",
  "fullName": "Demo Auditor",
  "email": "auditor@certverify.test",
  "roles": [
    "Auditor"
  ]
}
```

**What the Postman test checks**

- Status is 200
- Is the Auditor

## Refresh the access token

```http
POST /api/v1/auth/refresh
```

**Login:** No login

A new access token without a password. The refresh token is changed each time and works once.

**Headers:** `Cookie: __Host-refreshToken={{refreshToken}}`

**Example answer:** 200 OK

```json
{
  "accessToken": "...",
  "expiresIn": 900
}
```

**What the Postman test checks**

- Status is 200
- Gives an access token and a refresh cookie

## Logout

```http
POST /api/v1/auth/logout
```

**Login:** No login

Ends the session on the server.

**Headers:** `Cookie: __Host-refreshToken={{refreshToken}}`

**Example answer:** 204 No Content

**What the Postman test checks**

- Status is 204
