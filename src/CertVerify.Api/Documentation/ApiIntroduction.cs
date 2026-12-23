using CertVerify.Api.Setup;

namespace CertVerify.Api.Documentation;

/// <summary>The words at the top of the Swagger page, and one sentence for each group of endpoints.</summary>
internal static class ApiIntroduction
{
    /// <summary>The groups (tags) in the order of the page: first what anyone can try, then the work of the staff.</summary>
    public static IReadOnlyList<(string Name, string Description)> Groups { get; } =
    [
        ("Public verify", "Check a certificate. No login. The result is `Authentic`, `Revoked`, `Invalid` or `Tampered`. A field that is missing or has a wrong name is no error: it gives `Invalid` too."),
        ("Public ledger", "Proof that nobody rewrote the list of issued certificates. No login."),
        ("Auth", "Sign in with a password and a 6-digit code, stay signed in, and sign out."),
        ("Certificates", "From draft to issued: create, submit, approve or reject, revoke, and download the QR and the PDF."),
        ("Bulk uploads", "Many drafts from one Excel or CSV file, and one approval for all of them."),
        ("Master data", "The exams and the institutes that certificates name."),
        ("Staff accounts", "Invite staff, change their roles, and switch accounts off."),
        ("Dashboard", "The numbers on the first staff page."),
        ("Audit log", "Who did what, and when. It can be read, never changed."),
        ("Ledger", "Check that the whole ledger is unbroken."),
        ("Signing keys", "The keys that sign certificates, and the change to a new one."),
    ];

    public static string Text(IConfiguration configuration) =>
        $$"""
        The Web API of CertVerify, the certificate verification platform of an education board. The staff of the Board prepare, approve and issue signed certificates. Everyone can check a certificate, without a login.

        ## Try it now, without a login

        Open **Public verify**, choose `POST /api/v1/public/verify/search`, press **Try it out** and then **Execute**. If this server has the demo certificates, the example is a genuine one. Change one digit, and the answer is `Invalid`.

        ## Sign in on this page

        1. Send your email and password to `POST /api/v1/auth/login`.
        2. First login: send `setupToken` to `POST /api/v1/auth/2fa/setup`, add the key to an authenticator app on your phone, and send the first code to `POST /api/v1/auth/2fa/enable`. Every later login: send `challengeToken` and the 6-digit code to `POST /api/v1/auth/2fa`.
        3. Copy `accessToken` from the answer, press **Authorize** above the list and paste it, without the word Bearer. It works for 15 minutes.

        ## Who may do what

        | Role | May do |
        |---|---|
        | `Issuer` | Create, change and submit drafts, and upload files |
        | `Approver` | Approve, reject and revoke, but never approve or reject a certificate they created |
        | `Auditor` | Read the audit log and the last ledger check |
        | `SuperAdmin` | Everything above, and exams, institutes, staff accounts, signing keys and the ledger check |

        Every member of staff can read certificates, exams, institutes and the dashboard. The roles are read from the database with every request, so a change works at once.

        ## The life of a certificate

        | Step | Who | Status after it |
        |---|---|---|
        | Create | Issuer | `Draft` |
        | Submit | The same Issuer | `PendingApproval` |
        | Approve: number, signature and ledger entry | Another person, an Approver | `Issued` |
        | Reject, with a reason | Another person, an Approver | `Draft` |
        | Revoke, with a reason, for good | Approver | `Revoked` |

        ## Rules for every endpoint

        - Everything except files is JSON. Field names are in camelCase, and choices are words such as `Issued`.
        - Times are in UTC, for example `2026-12-21T04:42:00+00:00`. Days are in Bangladesh time, for example `2026-12-21`.
        - Long lists come in pages: `page` starts at 1, and `pageSize` is 20 when you leave it out and 100 at most. A number outside counts as the nearest one. The answer holds `items`, `page`, `pageSize` and `totalCount`.
        - Two people cannot overwrite each other: read a draft, keep its `ETag` header, and send it back in `If-Match` when you change the draft.

        ## Errors

        Every error is `application/problem+json` (RFC 9457):

        ```json
        {
          "type": "https://verify.example/errors/not-found",
          "title": "This certificate does not exist.",
          "status": 404,
          "traceId": "00-4b06e2219098ba2b9405b9594b5d83c2-6f726340218858bc-00"
        }
        ```

        Let your program decide by `type`: its last part, here `not-found`, is a code that never changes. Show `title` to the person. Each endpoint lists its own errors. These can come from any of them:

        | Status | When |
        |---|---|
        | 400 | A value has the wrong type, or the body is missing or is not valid JSON |
        | 401 | The access token is missing or does not work any more |
        | 403 | Your role may not do this |
        | 404 | There is no such address |
        | 405 | The address exists, but not with this method |
        | 413 | The JSON body is larger than 1 MB |
        | 415 | The body came without `Content-Type: application/json` |
        | 429 | Too many requests. The `Retry-After` header says how many seconds to wait |
        | 500 | A mistake in the server. The answer does not tell the cause, but `traceId` finds it in the log |

        ## Request limits

        For one address, in one minute: {{RateLimits.PerMinute(configuration, RateLimits.LoginPolicy)}} requests to sign in, {{RateLimits.PerMinute(configuration, RateLimits.PublicPolicy)}} to the public endpoints, {{RateLimits.PerMinute(configuration, RateLimits.SessionPolicy)}} to stay signed in or sign out, and {{RateLimits.PerMinute(configuration, policy: null)}} in all.
        """;
}
