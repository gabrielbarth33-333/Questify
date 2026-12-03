using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.ValueObjects;

[SuppressMessage("Design", "CA1008:Enums should have zero value", Justification = "The invitation status enum is persisted with only business states.")]
public enum InvitationStatus
{
    Pending = 1,
    Accepted = 2,
    Declined = 3,
    Cancelled = 4
}
