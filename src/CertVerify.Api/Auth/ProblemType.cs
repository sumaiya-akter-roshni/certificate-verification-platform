namespace CertVerify.Api.Auth;

/// <summary>
/// Every error that this API names itself (docs/05_API_Design.md section 6). An answer is made from one of these, and
/// the API description shows the same ones, so the two cannot disagree.
/// </summary>
/// <param name="Code">The end of <c>type</c> in the answer. It is stable: the staff pages switch on it.</param>
/// <param name="Meaning">When it comes, for the API description.</param>
/// <param name="Title">What the answer says to the person, unless the endpoint can say it more exactly.</param>
internal sealed record ProblemType(string Code, int Status, string Meaning, string Title)
{
    private const string UriBase = "https://verify.example/errors/";

    public static readonly ProblemType InvalidCredentials = new(
        "invalid-credentials", StatusCodes.Status401Unauthorized,
        "The email or the password is wrong, or the account is switched off or has no password yet. The answer does not say which.",
        "Email or password is wrong.");

    public static readonly ProblemType InviteInvalid = new(
        "invite-invalid", StatusCodes.Status401Unauthorized,
        "The invitation was used already, is older than 3 days, or was replaced by a newer one.",
        "This invitation was used already or is too old. Ask a Super Admin for a new one.");

    public static readonly ProblemType InvalidCode = new(
        "invalid-code", StatusCodes.Status401Unauthorized,
        "The 6-digit code is wrong.",
        "The code is wrong. Check the time on your phone and try again.");

    public static readonly ProblemType UsedCode = new(
        "used-code", StatusCodes.Status401Unauthorized,
        "This code was used already. Wait for the next one: the app shows a new code every 30 seconds.",
        "This code was used already. Wait for the next one in your app.");

    public static readonly ProblemType SessionExpired = new(
        "session-expired", StatusCodes.Status401Unauthorized,
        "The token from step 1 is wrong, older than 5 minutes, or for another step. Start again with email and password.",
        "Your session has ended. Please sign in again.");

    public static readonly ProblemType CrossSite = new(
        "cross-site", StatusCodes.Status403Forbidden,
        "The browser says that a page with another address sent this request.",
        "This request came from another site.");

    public static readonly ProblemType NotCreator = new(
        "not-creator", StatusCodes.Status403Forbidden,
        "Somebody else created this draft. Only the person who created it may do this.",
        "Only the person who created this draft can change it.");

    public static readonly ProblemType MakerChecker = new(
        "maker-checker", StatusCodes.Status403Forbidden,
        "You created this certificate, so another Approver must decide.",
        "You cannot approve or reject a certificate you created.");

    public static readonly ProblemType NotAllowed = new(
        "not-allowed", StatusCodes.Status403Forbidden,
        "Another Super Admin switched your account off or took your role away a moment ago.",
        "You are no Super Admin any more.");

    public static readonly ProblemType NotFound = new(
        "not-found", StatusCodes.Status404NotFound,
        "Nothing has this id.",
        "It does not exist.");

    public static readonly ProblemType UploadTimeout = new(
        "upload-timeout", StatusCodes.Status408RequestTimeout,
        "The file took more than a minute to arrive.",
        "The file took more than a minute to arrive. Try again.");

    public static readonly ProblemType DuplicateRoll = new(
        "duplicate-roll", StatusCodes.Status409Conflict,
        "A certificate with this roll number exists already in the same exam.",
        "SSC 2026 roll 104520 already exists.");

    public static readonly ProblemType InvalidStatus = new(
        "invalid-status", StatusCodes.Status409Conflict,
        "Its status does not allow this step. The title says why.",
        "Certificate is Issued, not Draft.");

    public static readonly ProblemType RecordMismatch = new(
        "record-mismatch", StatusCodes.Status409Conflict,
        "The stored record is not what was signed any more, so no file is made. Tell the Super Admin.",
        "The stored record no longer matches what was signed, so no QR is made. Report this to the Super Admin.");

    public static readonly ProblemType AlreadyExists = new(
        "already-exists", StatusCodes.Status409Conflict,
        "It is there already.",
        "SSC 2027 already exists.");

    public static readonly ProblemType EmailTaken = new(
        "email-taken", StatusCodes.Status409Conflict,
        "An account with this email address exists already.",
        "This email address already has an account.");

    public static readonly ProblemType OwnAccount = new(
        "own-account", StatusCodes.Status409Conflict,
        "This is your own account. Another Super Admin must do it, so there is always at least one.",
        "You cannot change your own account. Ask another Super Admin.");

    public static readonly ProblemType KidMismatch = new(
        "kid-mismatch", StatusCodes.Status409Conflict,
        "The key ID you typed is not the one of the key this server holds.",
        "This server holds key deb-2026-07. Type that key ID to make it the active key.");

    public static readonly ProblemType AlreadyActive = new(
        "already-active", StatusCodes.Status409Conflict,
        "The key this server holds is the active key already.",
        "Key deb-2026-07 is the active key already.");

    public static readonly ProblemType KeyUsedBefore = new(
        "key-used-before", StatusCodes.Status409Conflict,
        "The key this server holds was retired or marked as compromised before. A key is never made active again.",
        "Key deb-2026-01 was used before and is Retired. A key is never made active again: give this server a new key.");

    public static readonly ProblemType OldKeyNotTrusted = new(
        "old-key-not-trusted", StatusCodes.Status409Conflict,
        "The server does not trust the key that is active now, so after the change all its certificates would show Tampered.",
        "This server does not trust key deb-2026-01, so every certificate it signed would show Tampered. "
        + "Add its fingerprint to Signing:TrustedFingerprints and start the API again.");

    public static readonly ProblemType VersionMismatch = new(
        "version-mismatch", StatusCodes.Status412PreconditionFailed,
        "Somebody saved it after you opened it, or the value in `If-Match` is not the `ETag` of a draft. Load it again to see the newest version.",
        "Someone else saved this draft after you opened it. Reload to see the latest version.");

    public static readonly ProblemType FileTooLarge = new(
        "file-too-large", StatusCodes.Status413PayloadTooLarge,
        "The file is larger than 10 MB.",
        "The file is larger than 10 MB. Split it into smaller files.");

    /// <summary>The only one with <c>errors</c>: the reasons for each field.</summary>
    public static readonly ProblemType Validation = new(
        "validation", StatusCodes.Status422UnprocessableEntity,
        "Some fields are not valid. `errors` holds the reasons for each field.",
        "Some fields are not valid.");

    public static readonly ProblemType AccountLocked = new(
        "account-locked", StatusCodes.Status423Locked,
        "The password or the code was wrong 5 times, so the account is locked for 15 minutes.",
        "Account locked. Try again in 15 minutes.");

    public static readonly ProblemType IfMatchRequired = new(
        "if-match-required", StatusCodes.Status428PreconditionRequired,
        "The If-Match header is missing.",
        "Send the ETag you received in an If-Match header.");

    public static readonly ProblemType FilesBeingChecked = new(
        "files-being-checked", StatusCodes.Status429TooManyRequests,
        "The server is checking 2 other files at this moment. Try again in a minute.",
        "Other files are being checked right now. Try again in a minute.");

    public static readonly ProblemType TooManyUploads = new(
        "too-many-uploads", StatusCodes.Status429TooManyRequests,
        "You uploaded too many files in the last hour.",
        "You uploaded too many files in the last hour. Try again later.");

    public static readonly ProblemType SigningUnavailable = new(
        "signing-unavailable", StatusCodes.Status503ServiceUnavailable,
        "The server cannot sign now. Nothing was saved.",
        "The certificate could not be signed now, so nothing was saved. Try again later.");

    public static readonly ProblemType LedgerBusy = new(
        "ledger-busy", StatusCodes.Status503ServiceUnavailable,
        "Many certificates are being written to the ledger at this moment. Nothing was saved.",
        "Many certificates are being written to the ledger now, so nothing was saved. Try again in a minute.");

    public string Uri => UriBase + Code;

    /// <summary>The fields that the example in the description names. Only for <see cref="Validation"/>.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; private init; }

    /// <summary>The same error in the words of one endpoint.</summary>
    public ProblemType When(string meaning, string? title = null) => this with { Meaning = meaning, Title = title ?? Title };

    /// <summary><see cref="Validation"/> with an example: a field of this endpoint and what the answer says about it.</summary>
    public static ProblemType InvalidField(string field, string message, string? meaning = null) =>
        Validation with { Meaning = meaning ?? Validation.Meaning, Errors = new Dictionary<string, string[]> { [field] = [message] } };
}
