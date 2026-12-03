using Questify.Application.Abstractions;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupInvitationMutationServices(
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository)
{
    public IGroupRepository GroupRepository { get; } = groupRepository;

    public IGroupMemberRepository MemberRepository { get; } = memberRepository;
}
