using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class ActivityMappingTests
{
    [Fact]
    public void ActivityMapping_UsesExpectedTableColumnsAndConstraints()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Activity));

        Assert.NotNull(entity);
        Assert.Equal("activities", entity!.GetTableName());
        Assert.Equal("uuid", entity.FindProperty(nameof(Activity.Id))!.GetColumnType());
        Assert.Equal("uuid", entity.FindProperty(nameof(Activity.OwnerUserId))!.GetColumnType());
        Assert.Equal(100, entity.FindProperty(nameof(Activity.Title))!.GetMaxLength());
        Assert.Equal(1000, entity.FindProperty(nameof(Activity.Description))!.GetMaxLength());
        Assert.Equal("character varying(20)", entity.FindProperty(nameof(Activity.Category))!.GetColumnType());
        Assert.Equal("smallint", entity.FindProperty(nameof(Activity.Weight))!.GetColumnType());
        Assert.Equal("smallint", entity.FindProperty(nameof(Activity.Difficulty))!.GetColumnType());
        Assert.Equal("integer", entity.FindProperty(nameof(Activity.XpReward))!.GetColumnType());

        Assert.Contains(
            entity.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Activity.OwnerUserId), nameof(Activity.Status)]));
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_activities_owner_xor_group");
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_activities_xp_reward_between_1_and_100");
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_activities_recurrence_consistency");
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_activities_recurrence_days_bitmask");

        var recurrence = entity.FindNavigation(nameof(Activity.RecurrenceRule))!.TargetEntityType;
        Assert.Equal("recurrence_type", recurrence.FindProperty(nameof(RecurrenceRule.Type))!.GetColumnName());
        Assert.Equal("character varying(10)", recurrence.FindProperty(nameof(RecurrenceRule.Type))!.GetColumnType());
        Assert.Equal("smallint", recurrence.FindProperty(nameof(RecurrenceRule.DaysOfWeek))!.GetColumnType());
        Assert.Equal("recurrence_days_of_week", recurrence.FindProperty(nameof(RecurrenceRule.DaysOfWeek))!.GetColumnName());
    }

    [Fact]
    public void ActivityMapping_UsesXminAsConcurrencyToken()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Activity))!;
        var xmin = entity.FindProperty("xmin");

        Assert.NotNull(xmin);
        Assert.True(xmin!.IsConcurrencyToken);
        Assert.True(xmin.ValueGenerated == ValueGenerated.OnAddOrUpdate);
        Assert.Equal("xid", xmin.GetColumnType());
    }

    [Fact]
    public void ActivityEvaluationMapping_UsesImmutableHistoryColumnsAndIndex()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(ActivityEvaluation));

        Assert.NotNull(entity);
        Assert.Equal("activity_evaluations", entity!.GetTableName());
        Assert.Equal("smallint", entity.FindProperty(nameof(ActivityEvaluation.RequestedWeight))!.GetColumnType());
        Assert.Equal("smallint", entity.FindProperty(nameof(ActivityEvaluation.AcceptedDifficulty))!.GetColumnType());
        Assert.Equal("character varying(500)", entity.FindProperty(nameof(ActivityEvaluation.Justification))!.GetColumnType());
        Assert.Equal("numeric(3,2)", entity.FindProperty(nameof(ActivityEvaluation.Confidence))!.GetColumnType());
        Assert.Equal("char(64)", entity.FindProperty(nameof(ActivityEvaluation.InputHash))!.GetColumnType());
        Assert.Contains(
            entity.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual(["ActivityId", nameof(ActivityEvaluation.CreatedAt)])
                && (index.IsDescending ?? []).SequenceEqual([false, true]));
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_activity_evaluations_confidence_between_0_and_1");
    }

    private static QuestifyDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new QuestifyDbContext(options);
    }
}
