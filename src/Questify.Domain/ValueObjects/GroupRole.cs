using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.ValueObjects;

[SuppressMessage("Design", "CA1008:Enums should have zero value", Justification = "The role enum is persisted with only business roles.")]
public enum GroupRole
{
    Leader = 1,
    Member = 2
}
