using FluentValidation.Results;

namespace CertVerify.Application.Users;

public enum StaffStatus
{
    Done,
    Invalid,
    NotFound,
    EmailTaken,
    OwnAccount,
    SwitchedOff,

    /// <summary>The person who asks is no Super Admin any more.</summary>
    NotAllowed,
}

public sealed record StaffResult(StaffStatus Status, StaffMember? Member = null, StaffInvite? Invite = null, ValidationResult? Errors = null);
