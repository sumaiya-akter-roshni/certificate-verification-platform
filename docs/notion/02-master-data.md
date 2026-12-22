# 2. Master data

Lists for the certificate form. Any staff role.

## List exams

```http
GET /api/v1/exams
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

Newest first. Saves the first one for the next folder.

**Example answer:** 200 OK

```json
[
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b05",
    "type": "SSC",
    "year": 2026,
    "displayName": "SSC 2026"
  },
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b06",
    "type": "HSC",
    "year": 2026,
    "displayName": "HSC 2026"
  },
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b03",
    "type": "SSC",
    "year": 2025,
    "displayName": "SSC 2025"
  },
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b04",
    "type": "HSC",
    "year": 2025,
    "displayName": "HSC 2025"
  },
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b01",
    "type": "SSC",
    "year": 2024,
    "displayName": "SSC 2024"
  },
  {
    "id": "6a0c2f9b-3e1d-4b7a-8c21-0f1e2d3c4b02",
    "type": "HSC",
    "year": 2024,
    "displayName": "HSC 2024"
  }
]
```

**What the Postman test checks**

- Status is 200

## Search institutions

```http
GET /api/v1/institutions?search=&page=1&pageSize=20
```

**Login:** `Authorization: Bearer <access token>` of a staff member with the role **Issuer**

`search`: part of the name, or the EIIN. Saves the first one for the next folder.

**Example answer:** 200 OK

```json
{
  "items": [
    {
      "id": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a03",
      "eiin": "100003",
      "name": "Sample Girls' School and College",
      "district": "Narayanganj",
      "isActive": true
    },
    {
      "id": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a01",
      "eiin": "100001",
      "name": "Sample Govt. High School",
      "district": "Dhaka",
      "isActive": true
    },
    {
      "id": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a04",
      "eiin": "100004",
      "name": "Sample Ideal School",
      "district": "Gazipur",
      "isActive": true
    },
    {
      "id": "9d3e7a10-2b4c-4f6e-8a1b-3c5d7e9f1a02",
      "eiin": "100002",
      "name": "Sample Model College",
      "district": "Dhaka",
      "isActive": true
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 4
}
```

**What the Postman test checks**

- Status is 200
- Has at least one institution
