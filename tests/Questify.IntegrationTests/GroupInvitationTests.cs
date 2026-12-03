using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.Interfaces;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Questify.Domain.ValueObjects;
using Xunit;

#pragma warning disable CA1506, CA2234

namespace Questify.IntegrationTests;

public sealed class GroupInvitationTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory factory;

    public GroupInvitationTests(QuestifyApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Expired_pending_invitation_is_not_considered_pending_at_the_supplied_time()
    {
        await factory.ResetDatabaseAsync();
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var now = QuestifyApiFactory.DefaultUtcNow;
        var leader = User.Create(
            $"leader-{Guid.NewGuid():N}@example.com",
            $"leader_{Guid.NewGuid():N}"[..30],
            "Leader",
            "hash",
            "UTC",
            now);
        var target = User.Create(
            $"target-{Guid.NewGuid():N}@example.com",
            $"target_{Guid.NewGuid():N}"[..30],
            "Target",
            "hash",
            "UTC",
            now);
        var group = Group.Create("Invitations", null, "UTC", now);
        dbContext.Users.AddRange(leader, target);
        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(GroupMember.CreateLeader(group.Id, leader.Id, now));
        dbContext.GroupInvitations.Add(
            GroupInvitation.Create(group.Id, target.Id, leader.Id, now.AddDays(-8)));
        await dbContext.SaveChangesAsync();

        IGroupInvitationRepository repository = new GroupInvitationRepository(dbContext);

        Assert.False(await repository.ExistsPendingAsync(
            group.Id,
            target.Id,
            now,
            CancellationToken.None));
        Assert.True(await dbContext.GroupInvitations
            .AsNoTracking()
            .AnyAsync(invitation => invitation.Status == InvitationStatus.Pending));
    }

    [Fact]
    public async Task Send_use_case_persists_and_repository_lists_projected_isolated_invitations()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();

        await using var dbContext = CreateDbContext();
        var invitationRepository = new GroupInvitationRepository(dbContext);
        var useCase = CreateSendUseCase(dbContext, invitationRepository, seed.Leader.Id);

        await useCase.ExecuteAsync(
            new SendGroupInvitationCommand(seed.Group.Id, seed.Target.Username),
            CancellationToken.None);
        await dbContext.SaveChangesAsync();

        var sent = await invitationRepository.ListSentAsync(
            seed.Group.Id,
            CancellationToken.None);
        var received = await invitationRepository.ListReceivedAsync(
            seed.Target.Id,
            QuestifyApiFactory.DefaultUtcNow.UtcDateTime,
            CancellationToken.None);
        var otherGroup = await invitationRepository.ListSentAsync(
            Guid.NewGuid(),
            CancellationToken.None);

        var invitation = Assert.Single(sent);
        Assert.Equal(seed.Target.Id, invitation.InvitedUserId);
        Assert.Equal(seed.Target.Username, invitation.InvitedUsername);
        Assert.Equal(seed.Group.Name, invitation.GroupName);
        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        Assert.Equal(invitation.Id, Assert.Single(received).Id);
        Assert.Empty(otherGroup);
    }

    [Fact]
    public async Task Accept_after_group_archive_returns_not_found_and_does_not_add_member()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        var invitation = GroupInvitation.Create(
            seed.Group.Id,
            seed.Target.Id,
            seed.Leader.Id,
            QuestifyApiFactory.DefaultUtcNow);

        await using (var setup = CreateDbContext())
        {
            setup.GroupInvitations.Add(invitation);
            await setup.SaveChangesAsync();
        }

        await using (var archiveContext = CreateDbContext())
        {
            var archive = new ArchiveGroupUseCase(
                CreateAccess(archiveContext, seed.Leader.Id),
                new GroupRepository(archiveContext),
                new GroupMemberRepository(archiveContext),
                new UnitOfWork(archiveContext),
                factory.Clock);
            await archive.ExecuteAsync(seed.Group.Id, CancellationToken.None);
        }

        await using (var acceptContext = CreateDbContext())
        {
            var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
                CreateAcceptUseCase(
                        acceptContext,
                        seed.Target.Id,
                        new RecordingDispatcher())
                    .ExecuteAsync(invitation.Id, CancellationToken.None));

            Assert.Equal("not_found", exception.Code);
        }

        await using var verify = CreateDbContext();
        Assert.False(await verify.GroupMembers.AnyAsync(member =>
            member.GroupId == seed.Group.Id && member.UserId == seed.Target.Id));
        Assert.Equal(
            InvitationStatus.Pending,
            await verify.GroupInvitations
                .Where(item => item.Id == invitation.Id)
                .Select(item => item.Status)
                .SingleAsync());
    }

    [Fact]
    public async Task Send_after_group_archive_returns_not_found_and_does_not_create_invitation()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();

        await using (var archiveContext = CreateDbContext())
        {
            await new ArchiveGroupUseCase(
                    CreateAccess(archiveContext, seed.Leader.Id),
                    new GroupRepository(archiveContext),
                    new GroupMemberRepository(archiveContext),
                    new UnitOfWork(archiveContext),
                    factory.Clock)
                .ExecuteAsync(seed.Group.Id, CancellationToken.None);
        }

        await using (var sendContext = CreateDbContext())
        {
            var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
                CreateSendUseCase(
                        sendContext,
                        new GroupInvitationRepository(sendContext),
                        seed.Leader.Id)
                    .ExecuteAsync(
                        new SendGroupInvitationCommand(seed.Group.Id, seed.Target.Username),
                        CancellationToken.None));

            Assert.Equal("not_found", exception.Code);
        }

        await using var verify = CreateDbContext();
        Assert.False(await verify.GroupInvitations.AnyAsync(invitation =>
            invitation.GroupId == seed.Group.Id && invitation.InvitedUserId == seed.Target.Id));
    }

    [Fact]
    public async Task Update_with_stale_group_state_cannot_overwrite_archive()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();

        await using var updateContext = CreateDbContext();
        _ = await updateContext.Groups.SingleAsync(group => group.Id == seed.Group.Id);

        await using (var archiveContext = CreateDbContext())
        {
            await new ArchiveGroupUseCase(
                    CreateAccess(archiveContext, seed.Leader.Id),
                    new GroupRepository(archiveContext),
                    new GroupMemberRepository(archiveContext),
                    new UnitOfWork(archiveContext),
                    factory.Clock)
                .ExecuteAsync(seed.Group.Id, CancellationToken.None);
        }

        var update = new UpdateGroupUseCase(
            CreateAccess(updateContext, seed.Leader.Id),
            new GroupRepository(updateContext),
            new GroupMemberRepository(updateContext),
            new UnitOfWork(updateContext),
            factory.Clock);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            update.ExecuteAsync(
                seed.Group.Id,
                new UpdateGroupCommand("Sobrescrito", null, "UTC"),
                CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
        await using var verify = CreateDbContext();
        var persisted = await verify.Groups.AsNoTracking().SingleAsync(group => group.Id == seed.Group.Id);
        Assert.NotNull(persisted.ArchivedAt);
        Assert.Equal(seed.Group.Name, persisted.Name);
    }

    [Fact]
    public async Task Send_replaces_expired_invitation_and_enforces_group_capacity()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        var expired = GroupInvitation.Create(
            seed.Group.Id,
            seed.Target.Id,
            seed.Leader.Id,
            QuestifyApiFactory.DefaultUtcNow.AddDays(-8));

        await using (var setup = CreateDbContext())
        {
            setup.GroupInvitations.Add(expired);
            await setup.SaveChangesAsync();
        }

        await using (var dbContext = CreateDbContext())
        {
            var repository = new GroupInvitationRepository(dbContext);
            await CreateSendUseCase(dbContext, repository, seed.Leader.Id).ExecuteAsync(
                new SendGroupInvitationCommand(seed.Group.Id, seed.Target.Username),
                CancellationToken.None);
        }

        await using (var verify = CreateDbContext())
        {
            var invitations = await verify.GroupInvitations
                .AsNoTracking()
                .Where(item => item.GroupId == seed.Group.Id)
                .OrderBy(item => item.CreatedAt)
                .ToListAsync();
            Assert.Equal(2, invitations.Count);
            Assert.Equal(InvitationStatus.Cancelled, invitations[0].Status);
            Assert.Equal(InvitationStatus.Pending, invitations[1].Status);
        }

        var fullSeed = await ResetAndSeedFullGroupAsync();
        await using var fullContext = CreateDbContext();
        var fullRepository = new GroupInvitationRepository(fullContext);
        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            CreateSendUseCase(fullContext, fullRepository, fullSeed.Leader.Id).ExecuteAsync(
                new SendGroupInvitationCommand(fullSeed.Group.Id, fullSeed.Target.Username),
                CancellationToken.None));
        Assert.Equal("group_full", exception.Code);
    }

    [Fact]
    public async Task Duplicate_pending_invitation_is_rejected_by_unique_constraint()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        var first = GroupInvitation.Create(
            seed.Group.Id, seed.Target.Id, seed.Leader.Id, QuestifyApiFactory.DefaultUtcNow);
        var second = GroupInvitation.Create(
            seed.Group.Id, seed.Target.Id, seed.Leader.Id, QuestifyApiFactory.DefaultUtcNow);

        await using var dbContext = CreateDbContext();
        dbContext.GroupInvitations.Add(first);
        await dbContext.SaveChangesAsync();
        var unitOfWork = new UnitOfWork(dbContext);
        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            unitOfWork.ExecuteInTransactionAsync(async cancellationToken =>
            {
                dbContext.GroupInvitations.Add(second);
                await Task.CompletedTask;
            }));

        Assert.Equal("invitation_already_pending", exception.Code);
    }

    [Fact]
    public async Task Cancel_decline_and_wrong_user_or_group_are_isolated()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        var invite = GroupInvitation.Create(
            seed.Group.Id, seed.Target.Id, seed.Leader.Id, QuestifyApiFactory.DefaultUtcNow);
        var declineInvite = GroupInvitation.Create(
            seed.Group.Id, seed.Other.Id, seed.Leader.Id, QuestifyApiFactory.DefaultUtcNow);

        await using (var setup = CreateDbContext())
        {
            setup.GroupInvitations.AddRange(invite, declineInvite);
            await setup.SaveChangesAsync();
        }

        await using var dbContext = CreateDbContext();
        var repository = new GroupInvitationRepository(dbContext);
        var cancel = new CancelGroupInvitationUseCase(
            CreateAccess(dbContext, seed.Leader.Id),
            repository,
            new UnitOfWork(dbContext),
            factory.Clock,
            new GroupInvitationMutationServices(
                new GroupRepository(dbContext),
                new GroupMemberRepository(dbContext)));
        var decline = new DeclineGroupInvitationUseCase(
            CreateAccess(dbContext, seed.Other.Id),
            repository,
            new UnitOfWork(dbContext),
            factory.Clock,
            new GroupInvitationMutationServices(
                new GroupRepository(dbContext),
                new GroupMemberRepository(dbContext)));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            cancel.ExecuteAsync(Guid.NewGuid(), invite.Id, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            new DeclineGroupInvitationUseCase(
                CreateAccess(dbContext, seed.Leader.Id),
                repository,
                new UnitOfWork(dbContext),
                factory.Clock,
                new GroupInvitationMutationServices(
                    new GroupRepository(dbContext),
                    new GroupMemberRepository(dbContext)))
                .ExecuteAsync(invite.Id, CancellationToken.None));

        await cancel.ExecuteAsync(seed.Group.Id, invite.Id, CancellationToken.None);
        await decline.ExecuteAsync(declineInvite.Id, CancellationToken.None);

        Assert.Equal(
            InvitationStatus.Cancelled,
            await StatusAsync(invite.Id));
        Assert.Equal(
            InvitationStatus.Declined,
            await StatusAsync(declineInvite.Id));
    }

    [Fact]
    public async Task Group_lock_serializes_invitation_capacity_checks()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();

        await new GroupMemberRepository(firstContext).LockGroupAsync(
            seed.Group.Id,
            CancellationToken.None);
        var blocked = new GroupMemberRepository(secondContext).LockGroupAsync(
            seed.Group.Id,
            CancellationToken.None);
        var completed = await Task.WhenAny(blocked, Task.Delay(TimeSpan.FromSeconds(2)));

        Assert.NotSame(blocked, completed);
        await firstTransaction.CommitAsync();
        await blocked;
        await secondTransaction.RollbackAsync();
    }

    [Fact]
    public async Task Accept_concurrent_requests_create_one_membership_and_one_acceptance()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        var invitation = GroupInvitation.Create(
            seed.Group.Id,
            seed.Target.Id,
            seed.Leader.Id,
            QuestifyApiFactory.DefaultUtcNow);

        await using (var setup = CreateDbContext())
        {
            setup.GroupInvitations.Add(invitation);
            await setup.SaveChangesAsync();
        }

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        var firstDispatcher = new RecordingDispatcher();
        var secondDispatcher = new RecordingDispatcher();
        var first = CreateAcceptUseCase(firstContext, seed.Target.Id, firstDispatcher);
        var second = CreateAcceptUseCase(secondContext, seed.Target.Id, secondDispatcher);

        var results = await Task.WhenAll(
            ExecuteCaptureAsync(first, invitation.Id),
            ExecuteCaptureAsync(second, invitation.Id));

        Assert.Equal(1, results.Count(result => result.Response?.Status == InvitationStatus.Accepted));
        Assert.Equal(1, results.Count(result => result.Exception is not null));
        Assert.Single(
            firstDispatcher.Events.Concat(secondDispatcher.Events));

        await using var verify = CreateDbContext();
        Assert.Equal(
            1,
            await verify.GroupMembers.CountAsync(member =>
                member.GroupId == seed.Group.Id && member.UserId == seed.Target.Id));
        Assert.Equal(
            InvitationStatus.Accepted,
            await verify.GroupInvitations
                .Where(item => item.Id == invitation.Id)
                .Select(item => item.Status)
                .SingleAsync());
    }

    [Fact]
    public async Task Send_concurrent_requests_create_at_most_one_pending_invitation_and_classify_conflict()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        var first = CreateSendUseCase(
            firstContext,
            new GroupInvitationRepository(firstContext),
            seed.Leader.Id);
        var second = CreateSendUseCase(
            secondContext,
            new GroupInvitationRepository(secondContext),
            seed.Leader.Id);

        var results = await Task.WhenAll(
            ExecuteSendCaptureAsync(first, seed.Group.Id, seed.Target.Username),
            ExecuteSendCaptureAsync(second, seed.Group.Id, seed.Target.Username));

        var conflict = Assert.Single(results.Where(result => result.Exception is ConflictException));
        Assert.Equal("invitation_already_pending", ((ConflictException)conflict.Exception!).Code);

        await using var verify = CreateDbContext();
        Assert.Equal(
            1,
            await verify.GroupInvitations.CountAsync(invitation =>
                invitation.GroupId == seed.Group.Id
                && invitation.InvitedUserId == seed.Target.Id
                && invitation.Status == InvitationStatus.Pending));
    }

    [Fact]
    public async Task Removing_member_then_reinviting_and_accepting_preserves_progress()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        await using (var setup = CreateDbContext())
        {
            var progress = UserProgress.Create(seed.Target.Id, QuestifyApiFactory.DefaultUtcNow);
            progress.AddXp(125, QuestifyApiFactory.DefaultUtcNow);
            progress.RegisterActivityDay(new DateOnly(2030, 12, 1));
            setup.UserProgresses.Add(progress);
            setup.GroupMembers.Add(GroupMember.CreateMember(
                seed.Group.Id,
                seed.Target.Id,
                QuestifyApiFactory.DefaultUtcNow));
            await setup.SaveChangesAsync();
        }

        await using (var leaveContext = CreateDbContext())
        {
            var leave = new LeaveGroupUseCase(
                CreateAccess(leaveContext, seed.Target.Id),
                new GroupMemberRepository(leaveContext),
                new UnitOfWork(leaveContext));
            await leave.ExecuteAsync(seed.Group.Id, CancellationToken.None);
        }

        await using (var sendContext = CreateDbContext())
        {
            await CreateSendUseCase(
                    sendContext,
                    new GroupInvitationRepository(sendContext),
                    seed.Leader.Id)
                .ExecuteAsync(
                    new SendGroupInvitationCommand(seed.Group.Id, seed.Target.Username),
                    CancellationToken.None);
        }

        await using (var acceptContext = CreateDbContext())
        {
            var invitationId = await acceptContext.GroupInvitations
                .Where(invitation =>
                    invitation.GroupId == seed.Group.Id
                    && invitation.InvitedUserId == seed.Target.Id
                    && invitation.Status == InvitationStatus.Pending)
                .Select(invitation => invitation.Id)
                .SingleAsync();
            await CreateAcceptUseCase(
                    acceptContext,
                    seed.Target.Id,
                    new RecordingDispatcher())
                .ExecuteAsync(invitationId, CancellationToken.None);
        }

        await using var verify = CreateDbContext();
        var persistedProgress = await verify.UserProgresses
            .AsNoTracking()
            .SingleAsync(progress => progress.UserId == seed.Target.Id);
        Assert.Equal(125, persistedProgress.TotalXp);
        Assert.Equal(1, persistedProgress.CurrentStreak);
        Assert.NotNull(await verify.GroupMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(member =>
                member.GroupId == seed.Group.Id && member.UserId == seed.Target.Id));
    }

    [Fact]
    public async Task Invitation_routes_send_cancel_accept_decline_and_expiration_are_http_contracts()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "invite-leader");
        SetBearer(leaderClient, leader.Token);
        var create = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Convites HTTP", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var targetClient = factory.CreateClient();
        var target = await RegisterAsync(targetClient, "invite-target");
        SetBearer(targetClient, target.Token);
        using var otherClient = factory.CreateClient();
        var other = await RegisterAsync(otherClient, "invite-other");
        SetBearer(otherClient, other.Token);

        var send = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = target.Username });
        Assert.Equal(HttpStatusCode.NoContent, send.StatusCode);
        var duplicate = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = target.Username });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("invitation_already_pending", await ReadCodeAsync(duplicate));

        var otherInvitations = await otherClient.GetAsync("/api/v1/users/me/invitations");
        Assert.Equal(HttpStatusCode.OK, otherInvitations.StatusCode);
        using var otherJson = await JsonDocument.ParseAsync(await otherInvitations.Content.ReadAsStreamAsync());
        Assert.Empty(otherJson.RootElement.EnumerateArray());

        var received = await targetClient.GetAsync("/api/v1/users/me/invitations");
        using var receivedJson = await JsonDocument.ParseAsync(await received.Content.ReadAsStreamAsync());
        var invitationId = receivedJson.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsync(
            $"/api/v1/groups/{groupId}/invitations/{invitationId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync(
            $"/api/v1/groups/{groupId}/invitations/{invitationId}/cancel", null)).StatusCode);

        var resend = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = target.Username });
        Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);
        using var pendingJson = await JsonDocument.ParseAsync(
            await (await targetClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var pendingId = pendingJson.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddDays(8));
        try
        {
            var expired = await targetClient.PostAsync(
                $"/api/v1/users/me/invitations/{pendingId}/accept", null);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, expired.StatusCode);
            Assert.Equal("invitation_expired", await ReadCodeAsync(expired));
            var expiredDecline = await targetClient.PostAsync(
                $"/api/v1/users/me/invitations/{pendingId}/decline", null);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, expiredDecline.StatusCode);
            Assert.Equal("invitation_expired", await ReadCodeAsync(expiredDecline));
            var resendAfterExpiration = await leaderClient.PostAsJsonAsync(
                $"/api/v1/groups/{groupId}/invitations",
                new { usernameOrEmail = target.Username });
            Assert.Equal(HttpStatusCode.NoContent, resendAfterExpiration.StatusCode);
        }
        finally
        {
            factory.Clock.SetUtcNow(QuestifyApiFactory.DefaultUtcNow);
        }

        using var declineJson = await JsonDocument.ParseAsync(
            await (await targetClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var declineId = declineJson.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await targetClient.PostAsync(
            $"/api/v1/users/me/invitations/{declineId}/decline", null)).StatusCode);
    }

    [Fact]
    public async Task Repeated_or_already_responded_invitation_actions_return_not_pending()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "repeat-leader");
        SetBearer(leaderClient, leader.Token);
        var create = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Convites repetidos", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var acceptedClient = factory.CreateClient();
        var accepted = await RegisterAsync(acceptedClient, "repeat-accepted");
        SetBearer(acceptedClient, accepted.Token);
        await SendInvitationAsync(leaderClient, groupId, accepted.Username);
        var acceptedInvitationId = await ReceivedInvitationIdAsync(acceptedClient);
        Assert.Equal(HttpStatusCode.NoContent, (await acceptedClient.PostAsync(
            $"/api/v1/users/me/invitations/{acceptedInvitationId}/accept", null)).StatusCode);
        var repeatedAccept = await acceptedClient.PostAsync(
            $"/api/v1/users/me/invitations/{acceptedInvitationId}/accept", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repeatedAccept.StatusCode);
        Assert.Equal("invitation_not_pending", await ReadCodeAsync(repeatedAccept));

        using var declinedClient = factory.CreateClient();
        var declined = await RegisterAsync(declinedClient, "repeat-declined");
        SetBearer(declinedClient, declined.Token);
        await SendInvitationAsync(leaderClient, groupId, declined.Username);
        var declinedInvitationId = await ReceivedInvitationIdAsync(declinedClient);
        Assert.Equal(HttpStatusCode.NoContent, (await declinedClient.PostAsync(
            $"/api/v1/users/me/invitations/{declinedInvitationId}/decline", null)).StatusCode);
        var repeatedDecline = await declinedClient.PostAsync(
            $"/api/v1/users/me/invitations/{declinedInvitationId}/decline", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repeatedDecline.StatusCode);
        Assert.Equal("invitation_not_pending", await ReadCodeAsync(repeatedDecline));

        using var cancelledClient = factory.CreateClient();
        var cancelled = await RegisterAsync(cancelledClient, "repeat-cancelled");
        SetBearer(cancelledClient, cancelled.Token);
        await SendInvitationAsync(leaderClient, groupId, cancelled.Username);
        var cancelledInvitationId = await ReceivedInvitationIdAsync(cancelledClient);
        var cancelPath = $"/api/v1/groups/{groupId}/invitations/{cancelledInvitationId}/cancel";
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsync(cancelPath, null)).StatusCode);
        var repeatedCancel = await leaderClient.PostAsync(cancelPath, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repeatedCancel.StatusCode);
        Assert.Equal("invitation_not_pending", await ReadCodeAsync(repeatedCancel));

        var cancelResponded = await leaderClient.PostAsync(
            $"/api/v1/groups/{groupId}/invitations/{declinedInvitationId}/cancel", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancelResponded.StatusCode);
        Assert.Equal("invitation_not_pending", await ReadCodeAsync(cancelResponded));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Send_invitation_with_empty_username_or_email_returns_validation_error(
        string? usernameOrEmail)
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client, "inv-invalid");
        SetBearer(client, leader.Token);
        var create = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Convites inválidos", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Archive_then_cancel_invitation_returns_not_found_without_mutating_invitation()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "arc-cancel-lead");
        SetBearer(leaderClient, leader.Token);
        var create = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Archive cancel", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var targetClient = factory.CreateClient();
        var target = await RegisterAsync(targetClient, "arc-cancel-target");
        SetBearer(targetClient, target.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = target.Username })).StatusCode);
        using var received = await JsonDocument.ParseAsync(
            await (await targetClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var invitationId = received.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent,
            (await leaderClient.PostAsync($"/api/v1/groups/{groupId}/archive", null)).StatusCode);
        var cancel = await leaderClient.PostAsync(
            $"/api/v1/groups/{groupId}/invitations/{invitationId}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        await using var verify = CreateDbContext();
        Assert.Equal(
            InvitationStatus.Pending,
            await verify.GroupInvitations.Where(item => item.Id == invitationId)
                .Select(item => item.Status).SingleAsync());
    }

    [Fact]
    public async Task Archive_then_decline_invitation_returns_not_found_without_mutating_invitation()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "arc-decline-lead");
        SetBearer(leaderClient, leader.Token);
        var create = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Archive decline", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var targetClient = factory.CreateClient();
        var target = await RegisterAsync(targetClient, "arc-decline-target");
        SetBearer(targetClient, target.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = target.Username })).StatusCode);
        using var received = await JsonDocument.ParseAsync(
            await (await targetClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var invitationId = received.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent,
            (await leaderClient.PostAsync($"/api/v1/groups/{groupId}/archive", null)).StatusCode);
        var decline = await targetClient.PostAsync(
            $"/api/v1/users/me/invitations/{invitationId}/decline", null);

        Assert.Equal(HttpStatusCode.NotFound, decline.StatusCode);
        await using var verify = CreateDbContext();
        Assert.Equal(
            InvitationStatus.Pending,
            await verify.GroupInvitations.Where(item => item.Id == invitationId)
                .Select(item => item.Status).SingleAsync());
    }

    private static async Task<RegisteredUser> RegisterAsync(HttpClient client, string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{prefix}.{suffix}@example.com",
            username = $"{prefix.Replace("-", "_", StringComparison.Ordinal)}_{suffix}",
            displayName = prefix,
            password = "Senha-forte-123!",
            timeZoneId = "UTC"
        });
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var user = json.RootElement.GetProperty("user");
        return new RegisteredUser(
            json.RootElement.GetProperty("accessToken").GetString()!,
            user.GetProperty("username").GetString()!);
    }

    private static void SetBearer(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task SendInvitationAsync(
        HttpClient leaderClient,
        Guid groupId,
        string username)
    {
        var response = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = username });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<Guid> ReceivedInvitationIdAsync(HttpClient client)
    {
        using var json = await JsonDocument.ParseAsync(
            await (await client.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        return json.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
    }

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("code").GetString();
    }

    private sealed record RegisteredUser(string Token, string Username);

    private async Task<Seed> SeedAsync()
    {
        await using var dbContext = CreateDbContext();
        var now = QuestifyApiFactory.DefaultUtcNow;
        var suffix = Guid.NewGuid().ToString("N");
        var leader = User.Create($"leader-{suffix}@example.com", $"leader_{suffix}"[..30], "Leader", "hash", "UTC", now);
        var target = User.Create($"target-{suffix}@example.com", $"target_{suffix}"[..30], "Target", "hash", "UTC", now);
        var other = User.Create($"other-{suffix}@example.com", $"other_{suffix}"[..30], "Other", "hash", "UTC", now);
        var group = Group.Create($"Invitations-{suffix}", null, "UTC", now);
        dbContext.Users.AddRange(leader, target, other);
        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(GroupMember.CreateLeader(group.Id, leader.Id, now));
        await dbContext.SaveChangesAsync();
        return new Seed(group, leader, target, other);
    }

    private async Task<Seed> ResetAndSeedFullGroupAsync()
    {
        await factory.ResetDatabaseAsync();
        var seed = await SeedAsync();
        await using var dbContext = CreateDbContext();
        for (var index = 0; index < 29; index++)
        {
            var member = User.Create(
                $"member-{index}-{Guid.NewGuid():N}@example.com",
                $"member_{index}_{Guid.NewGuid():N}"[..30],
                $"Member {index}",
                "hash",
                "UTC",
                QuestifyApiFactory.DefaultUtcNow);
            dbContext.Users.Add(member);
            dbContext.GroupMembers.Add(GroupMember.CreateMember(
                seed.Group.Id,
                member.Id,
                QuestifyApiFactory.DefaultUtcNow));
        }

        await dbContext.SaveChangesAsync();
        return seed;
    }

    private SendGroupInvitationUseCase CreateSendUseCase(
        QuestifyDbContext dbContext,
        IGroupInvitationRepository invitationRepository,
        Guid userId) =>
        new(
            CreateAccess(dbContext, userId),
            invitationRepository,
            new GroupMemberRepository(dbContext),
            new UnitOfWork(dbContext),
            new GroupInvitationServices(
                new UserRepository(dbContext),
                factory.Clock,
                new GroupLimitsOptions()));

    private AcceptGroupInvitationUseCase CreateAcceptUseCase(
        QuestifyDbContext dbContext,
        Guid userId,
        IEventDispatcher dispatcher) =>
        new(
            new IntegrationCurrentUser(userId),
            new GroupInvitationRepository(dbContext),
            new GroupMemberRepository(dbContext),
            new UnitOfWork(dbContext),
            new GroupAcceptanceServices(
                new GroupRepository(dbContext),
                dispatcher,
                factory.Clock,
                new GroupLimitsOptions()));

    private static async Task<AcceptResult> ExecuteCaptureAsync(
        AcceptGroupInvitationUseCase useCase,
        Guid invitationId)
    {
        try
        {
            return new AcceptResult(
                await useCase.ExecuteAsync(invitationId, CancellationToken.None),
                null);
        }
        catch (ApplicationExceptionBase exception)
        {
            return new AcceptResult(null, exception);
        }
    }

    private static async Task<SendResult> ExecuteSendCaptureAsync(
        SendGroupInvitationUseCase useCase,
        Guid groupId,
        string username)
    {
        try
        {
            await useCase.ExecuteAsync(
                new SendGroupInvitationCommand(groupId, username),
                CancellationToken.None);
            return new SendResult(null);
        }
        catch (ApplicationExceptionBase exception)
        {
            return new SendResult(exception);
        }
    }

    private static GroupAccessService CreateAccess(QuestifyDbContext dbContext, Guid userId) =>
        new(
            new IntegrationCurrentUser(userId),
            new GroupRepository(dbContext),
            new GroupMemberRepository(dbContext));

    private QuestifyDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql(factory.DatabaseConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    private async Task<InvitationStatus> StatusAsync(Guid invitationId)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.GroupInvitations
            .Where(item => item.Id == invitationId)
            .Select(item => item.Status)
            .SingleAsync();
    }

    private sealed record Seed(Group Group, User Leader, User Target, User Other);

    private sealed record AcceptResult(
        AcceptGroupInvitationResponse? Response,
        Exception? Exception);

    private sealed record SendResult(Exception? Exception);

    private sealed class RecordingDispatcher : IEventDispatcher
    {
        public List<GroupMemberJoined> Events { get; } = [];

        public Task PublishAsync<TEvent>(
            TEvent domainEvent,
            CancellationToken cancellationToken)
        {
            if (domainEvent is GroupMemberJoined joined)
            {
                Events.Add(joined);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class IntegrationCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public bool IsAuthenticated => true;
    }
}
