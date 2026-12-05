using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class GroupActivityTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory factory;

    public GroupActivityTests(QuestifyApiFactory factory) => this.factory = factory;

    [Fact]
    public async Task Active_member_can_complete_group_activity_but_non_member_cannot()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Conclusão membro");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "America/Sao_Paulo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        using var outsiderClient = factory.CreateClient();
        var outsider = await RegisterAsync(outsiderClient, "America/Sao_Paulo");
        SetBearer(outsiderClient, outsider.Token);

        var memberCompletion = await CompleteAsync(memberClient, activityId);
        var outsiderCompletion = await CompleteAsync(outsiderClient, activityId);

        Assert.Equal(HttpStatusCode.Created, memberCompletion.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCompletion.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(outsiderCompletion));
    }

    [Fact]
    public async Task Members_completing_same_group_occurrence_get_independent_progress()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "XP independente");

        using var firstMemberClient = factory.CreateClient();
        var firstMember = await RegisterAsync(firstMemberClient, "America/Sao_Paulo");
        SetBearer(firstMemberClient, firstMember.Token);
        await InviteAndAcceptAsync(leaderClient, firstMemberClient, firstMember.Username, groupId);

        using var secondMemberClient = factory.CreateClient();
        var secondMember = await RegisterAsync(secondMemberClient, "America/Sao_Paulo");
        SetBearer(secondMemberClient, secondMember.Token);
        await InviteAndAcceptAsync(leaderClient, secondMemberClient, secondMember.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        var first = await CompleteAsync(firstMemberClient, activityId);
        var firstProgress = await ReadProgressTotalAsync(firstMemberClient);
        var secondBefore = await ReadProgressTotalAsync(secondMemberClient);
        var second = await CompleteAsync(secondMemberClient, activityId);
        var secondProgress = await ReadProgressTotalAsync(secondMemberClient);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.True(firstProgress > 0);
        Assert.Equal(0, secondBefore);
        Assert.True(secondProgress > 0);
        Assert.Equal(2, await CountActivityCompletionsAsync(activityId));
        Assert.Equal(
            1,
            await CountUserCompletionsAsync(activityId, firstMember.UserId));
        Assert.Equal(
            1,
            await CountUserCompletionsAsync(activityId, secondMember.UserId));
    }

    [Fact]
    public async Task Late_member_acceptance_does_not_backfill_completion_or_xp()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Entrada tardia");
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        var leaderCompletion = await CompleteAsync(leaderClient, activityId);

        using var lateMemberClient = factory.CreateClient();
        var lateMember = await RegisterAsync(lateMemberClient, "America/Sao_Paulo");
        SetBearer(lateMemberClient, lateMember.Token);
        await InviteAndAcceptAsync(
            leaderClient,
            lateMemberClient,
            lateMember.Username,
            groupId);

        Assert.Equal(HttpStatusCode.Created, leaderCompletion.StatusCode);
        Assert.Equal(0, await ReadProgressTotalAsync(lateMemberClient));
        Assert.Equal(1, await CountActivityCompletionsAsync(activityId));
        Assert.Equal(
            0,
            await CountUserCompletionsAsync(activityId, lateMember.UserId));
    }

    [Fact]
    public async Task Group_activity_completions_lists_each_member_separately()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Leitura conclusões");

        using var firstMemberClient = factory.CreateClient();
        var firstMember = await RegisterAsync(firstMemberClient, "America/Sao_Paulo");
        SetBearer(firstMemberClient, firstMember.Token);
        await InviteAndAcceptAsync(leaderClient, firstMemberClient, firstMember.Username, groupId);

        using var secondMemberClient = factory.CreateClient();
        var secondMember = await RegisterAsync(secondMemberClient, "America/Sao_Paulo");
        SetBearer(secondMemberClient, secondMember.Token);
        await InviteAndAcceptAsync(leaderClient, secondMemberClient, secondMember.Username, groupId);

        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);
        Assert.Equal(HttpStatusCode.Created, (await CompleteAsync(firstMemberClient, activityId)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CompleteAsync(secondMemberClient, activityId)).StatusCode);

        using var response = await leaderClient.GetAsync(
            new Uri(
                $"/api/v1/groups/{groupId}/activities/{activityId}/completions",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(
            new[] { firstMember.UserId, secondMember.UserId }.OrderBy(id => id),
            items!.RootElement.EnumerateArray()
                .Select(item => item.GetProperty("userId").GetGuid())
                .OrderBy(id => id));
    }

    [Fact]
    public async Task Group_activity_completions_return_not_found_for_non_member()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Conclusões não membro");
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        using var outsiderClient = factory.CreateClient();
        var outsider = await RegisterAsync(outsiderClient, "America/Sao_Paulo");
        SetBearer(outsiderClient, outsider.Token);

        using var response = await outsiderClient.GetAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}/completions",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Group_activity_completions_return_not_found_for_archived_group()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client, "America/Sao_Paulo");
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Conclusões grupo arquivado");
        var activityId = await CreateGroupActivityAsync(client, groupId);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.PostAsync(
                new Uri($"/api/v1/groups/{groupId}/archive", UriKind.Relative),
                null)).StatusCode);

        using var response = await client.GetAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}/completions",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Group_activity_completions_return_not_found_for_archived_activity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client, "America/Sao_Paulo");
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Conclusões atividade arquivada");
        var activityId = await CreateGroupActivityAsync(client, groupId);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteAsync(new Uri(
                $"/api/v1/groups/{groupId}/activities/{activityId}",
                UriKind.Relative))).StatusCode);

        using var response = await client.GetAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}/completions",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Group_activity_completions_return_not_found_for_mismatched_group_and_activity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client, "America/Sao_Paulo");
        SetBearer(client, leader.Token);
        var firstGroupId = await CreateGroupAsync(client, "Primeiro grupo");
        var secondGroupId = await CreateGroupAsync(client, "Segundo grupo");
        var activityId = await CreateGroupActivityAsync(client, firstGroupId);

        using var response = await client.GetAsync(
            new Uri($"/api/v1/groups/{secondGroupId}/activities/{activityId}/completions",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Active_group_activity_appears_in_member_agenda_with_group_scope()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Agenda grupo");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "Asia/Tokyo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        using var agenda = await memberClient.GetAsync(
            new Uri("/api/v1/users/me/agenda", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, agenda.StatusCode);
        using var body = await JsonDocument.ParseAsync(await agenda.Content.ReadAsStreamAsync());
        var items = body.RootElement.EnumerateArray()
            .Where(item => item.GetProperty("activityId").GetGuid() == activityId)
            .ToArray();
        Assert.NotEmpty(items);
        var item = items[0];
        Assert.Equal("Group", item.GetProperty("scope").GetString());
        Assert.Equal(groupId, item.GetProperty("groupId").GetGuid());

        await RemoveMembershipAsync(groupId, member.UserId);
        using var removedAgenda = await memberClient.GetAsync(
            new Uri("/api/v1/users/me/agenda", UriKind.Relative));
        using var removedBody =
            await JsonDocument.ParseAsync(await removedAgenda.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(
            removedBody.RootElement.EnumerateArray(),
            entry => entry.GetProperty("activityId").GetGuid() == activityId);
    }

    [Fact]
    public async Task Ex_member_cannot_complete_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Ex membro");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "America/Sao_Paulo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await leaderClient.DeleteAsync(new Uri(
                $"/api/v1/groups/{groupId}/members/{member.UserId}",
                UriKind.Relative))).StatusCode);

        var response = await CompleteAsync(memberClient, activityId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Completion_waits_for_membership_removal_and_is_rejected_without_side_effects()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Remoção concorrente");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "America/Sao_Paulo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        await using var removalContext = CreateDbContext();
        await using var removalTransaction =
            await removalContext.Database.BeginTransactionAsync();
        await new GroupMemberRepository(removalContext).LockGroupAsync(
            groupId,
            CancellationToken.None);
        await removalContext.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"group_members\" WHERE \"group_id\" = {groupId} AND \"user_id\" = {member.UserId}");

        var completionTask = CompleteAsync(memberClient, activityId);
        await Task.Delay(TimeSpan.FromMilliseconds(250));
        await removalTransaction.CommitAsync();

        using var response = await completionTask;
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
        Assert.Equal(0, await CountUserCompletionsAsync(activityId, member.UserId));
        Assert.Equal(0, await CountUserXpTransactionsAsync(member.UserId));
        Assert.Equal(0, await ReadProgressTotalAsync(memberClient));
    }

    [Fact]
    public async Task Group_creator_removed_from_membership_cannot_complete_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Criador removido");
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        await RemoveMembershipAsync(groupId, leader.UserId);

        var response = await CompleteAsync(leaderClient, activityId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Group_creator_cannot_complete_activity_after_group_is_archived()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Grupo arquivado");
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await leaderClient.PostAsync(
                new Uri($"/api/v1/groups/{groupId}/archive", UriKind.Relative),
                null)).StatusCode);

        var response = await CompleteAsync(leaderClient, activityId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Group_member_duplicate_completion_returns_conflict()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Duplicada");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "America/Sao_Paulo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        var first = await CompleteAsync(memberClient, activityId);
        var second = await CompleteAsync(memberClient, activityId);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("occurrence_already_completed", await ReadProblemCodeAsync(second));
        Assert.Equal(1, await CountActivityCompletionsAsync(activityId));
    }

    [Fact]
    public async Task Group_member_concurrent_duplicate_completion_persists_one_completion()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Concorrente");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "America/Sao_Paulo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => CompleteAsync(memberClient, activityId)));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Equal(1, await CountActivityCompletionsAsync(activityId));
        Assert.Equal(1, await CountUserXpTransactionsAsync(member.UserId));
    }

    [Fact]
    public async Task Members_use_their_own_timezone_at_occurrence_boundary()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "America/Sao_Paulo");
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Fuso horário");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "Asia/Tokyo");
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);
        var activityId = await CreateGroupActivityAsync(leaderClient, groupId);

        var leaderResponse = await CompleteAsync(leaderClient, activityId);
        var memberResponse = await CompleteAsync(memberClient, activityId);
        var leaderCompletion = await leaderResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var memberCompletion = await memberResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var utcNow = factory.Clock.GetUtcNow().UtcDateTime;

        Assert.Equal(HttpStatusCode.Created, leaderResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, memberResponse.StatusCode);
        Assert.Equal(
            DateOnly.FromDateTime(utcNow.AddHours(-3)),
            DateOnly.Parse(
                leaderCompletion!.RootElement.GetProperty("occurrenceDate").GetString()!,
                CultureInfo.InvariantCulture));
        Assert.Equal(
            DateOnly.FromDateTime(utcNow.AddHours(9)),
            DateOnly.Parse(
                memberCompletion!.RootElement.GetProperty("occurrenceDate").GetString()!,
                CultureInfo.InvariantCulture));
        Assert.NotEqual(
            leaderCompletion.RootElement.GetProperty("occurrenceDate").GetString(),
            memberCompletion.RootElement.GetProperty("occurrenceDate").GetString());
    }

    [Fact]
    public async Task Leader_can_create_and_list_group_activities()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);

        var groupId = await CreateGroupAsync(client, "Atividades");

        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities",
            new
            {
                title = "Estudar C#",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = new
                {
                    type = "None",
                    startDate = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime)
                }
            });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var activity = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        Assert.Equal("Group", activity.RootElement.GetProperty("scope").GetString());
        Assert.Equal(groupId, activity.RootElement.GetProperty("groupId").GetGuid());

        var list = await client.GetAsync(new Uri($"/api/v1/groups/{groupId}/activities", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listed = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.Contains(listed.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == activity.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Member_cannot_create_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Membros");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient);
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);

        var response = await memberClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Membro"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Non_member_cannot_create_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Isolamento");

        using var otherClient = factory.CreateClient();
        var other = await RegisterAsync(otherClient);
        SetBearer(otherClient, other.Token);

        var response = await otherClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Fora"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_group_activity_request_returns_bad_request()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Inválida");

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("x"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Evaluator_failure_returns_unavailable_without_persistence()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Avaliador");
        var before = await CountRowsAsync();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("[[falha]] tarefa"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ai_evaluation_unavailable", await ReadProblemCodeAsync(response));
        Assert.Equal(before, await CountRowsAsync());
    }

    [Fact]
    public async Task Active_group_activity_limit_returns_unprocessable_entity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Limite");
        await SeedActiveGroupActivitiesAsync(groupId, leader.UserId, 50);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Limite"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("activity_limit_reached", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Leader_can_update_and_archive_group_activity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Editar");
        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        var update = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}", ValidRequest("Atualizada"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var archive = await client.DeleteAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

        var list = await client.GetAsync(
            new Uri($"/api/v1/groups/{groupId}/activities", UriKind.Relative));
        using var listed = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(listed.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == activityId);
    }

    [Fact]
    public async Task Update_with_null_recurrence_returns_validation_error()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Recorrência inválida");
        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}",
            new
            {
                title = "Alterada",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = (object?)null
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Member_cannot_update_or_archive_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Membro editar");
        var create = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient);
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);

        var update = await memberClient.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}", ValidRequest("Alterada"));
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        var archive = await memberClient.DeleteAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, archive.StatusCode);
    }

    private static async Task<RegisteredUser> RegisterAsync(
        HttpClient client,
        string timeZoneId = "UTC")
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"group-activity.{suffix}@example.com",
            username = $"group_activity_{suffix}",
            displayName = "Group activity",
            password = "Senha-forte-123!",
            timeZoneId
        });
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var user = json.RootElement.GetProperty("user");
        return new RegisteredUser(
            json.RootElement.GetProperty("accessToken").GetString()!,
            user.GetProperty("id").GetGuid(),
            user.GetProperty("username").GetString()!);
    }

    private static async Task<Guid> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name, description = (string?)null, timeZoneId = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task InviteAndAcceptAsync(
        HttpClient leaderClient,
        HttpClient memberClient,
        string username,
        Guid groupId)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = username })).StatusCode);
        using var invitations = await JsonDocument.ParseAsync(
            await (await memberClient.GetAsync(
                new Uri("/api/v1/users/me/invitations", UriKind.Relative))).Content.ReadAsStreamAsync());
        var invitationId = invitations.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await memberClient.PostAsync(
                new Uri($"/api/v1/users/me/invitations/{invitationId}/accept", UriKind.Relative),
                null)).StatusCode);
    }

    private static object ValidRequest(string title) => new
    {
        title,
        description = "Descrição",
        category = "Studies",
        weight = 3,
        difficulty = 3,
        estimatedDurationMinutes = 30,
        recurrence = new
        {
            type = "None",
            startDate = new DateOnly(2030, 12, 1)
        }
    };

    private async Task<Guid> CreateGroupActivityAsync(HttpClient client, Guid groupId)
    {
        var startDate = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime);
        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities",
            new
            {
                title = $"Concluir grupo {Guid.NewGuid():N}",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = new
                {
                    type = "Daily",
                    startDate
                }
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private QuestifyDbContext CreateDbContext()
    {
        return new QuestifyDbContext(
            new DbContextOptionsBuilder<QuestifyDbContext>()
                .UseNpgsql(factory.DatabaseConnectionString)
                .UseSnakeCaseNamingConvention()
                .Options);
    }

    private static Task<HttpResponseMessage> CompleteAsync(HttpClient client, Guid activityId) =>
        client.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            null);

    private static async Task<long> ReadProgressTotalAsync(HttpClient client)
    {
        using var response = await client.GetAsync(
            new Uri("/api/v1/users/me/progress", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("totalXp").GetInt64();
    }

    private async Task<int> CountActivityCompletionsAsync(Guid activityId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return await db.ActivityCompletions.CountAsync(item => item.ActivityId == activityId);
    }

    private async Task<int> CountUserCompletionsAsync(Guid activityId, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return await db.ActivityCompletions.CountAsync(
            item => item.ActivityId == activityId && item.UserId == userId);
    }

    private async Task<int> CountUserXpTransactionsAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return await db.XpTransactions.CountAsync(item => item.UserId == userId);
    }

    private async Task RemoveMembershipAsync(Guid groupId, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"group_members\" WHERE \"group_id\" = {groupId} AND \"user_id\" = {userId}");
    }

    private async Task<(int Activities, int Evaluations)> CountRowsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return (
            await db.Activities.CountAsync(),
            await db.ActivityEvaluations.CountAsync());
    }

    private async Task SeedActiveGroupActivitiesAsync(Guid groupId, Guid userId, int count)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        for (var index = 0; index < count; index++)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "activities"
                    ("id", "owner_user_id", "created_by_user_id", "title", "description",
                     "category", "weight", "difficulty", "estimated_duration_minutes", "xp_reward",
                     "recurrence_type", "recurrence_start_date", "recurrence_end_date",
                     "recurrence_days_of_week", "recurrence_day_of_month", "status",
                     "created_at", "updated_at", "archived_at", "group_id")
                VALUES
                    ({Guid.NewGuid()}, {null}, {userId}, {$"Grupo {index}"}, {null},
                     {"Studies"}, {3}, {3}, {30}, {10}, {"None"}, {today}, {null},
                     {0}, {null}, {"Active"}, {now}, {now}, {null}, {groupId});
                """);
        }
    }

    private static void SetBearer(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var json = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return json!.RootElement.GetProperty("code").GetString();
    }

    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record RegisteredUser(string Token, Guid UserId, string Username);
}
