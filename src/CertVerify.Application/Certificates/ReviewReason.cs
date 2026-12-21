namespace CertVerify.Application.Certificates;

/// <summary>The reason an Approver must write to reject or revoke.</summary>
internal static class ReviewReason
{
    public const int MinLength = 5;
    public const int MaxLength = 500;

    /// <summary>The reason without spaces around it, or the message to show next to the field.</summary>
    public static (string Text, string? Error) Read(string? reason, string purpose)
    {
        var text = reason?.Trim() ?? "";
        return text.Length is < MinLength or > MaxLength
            ? (text, $"Write a reason of {MinLength} to {MaxLength} characters, {purpose}.")
            : (text, null);
    }
}
