using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;

namespace Questify.Infrastructure.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexes(builder);
        ConfigureRelationships(builder);
        ConfigureRecurrence(builder);
    }

    private static void ConfigureTable(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("activities", table =>
        {
            ConfigureIdentityAndValueChecks(table);
            ConfigureRecurrenceChecks(table);
            ConfigureStatusChecks(table);
        });
    }

    private static void ConfigureIdentityAndValueChecks(
        TableBuilder<Activity> table)
    {
        table.HasCheckConstraint(
            "ck_activities_owner_xor_group",
            "(\"owner_user_id\" IS NOT NULL) <> (\"group_id\" IS NOT NULL)");
        table.HasCheckConstraint(
            "ck_activities_title_min_length",
            "char_length(trim(\"title\")) >= 3");
        table.HasCheckConstraint(
            "ck_activities_category",
            "\"category\" IN ('None', 'Studies', 'Health', 'Work', 'Personal', 'Leisure', 'Other')");
        table.HasCheckConstraint(
            "ck_activities_weight_between_1_and_5",
            "\"weight\" BETWEEN 1 AND 5");
        table.HasCheckConstraint(
            "ck_activities_difficulty_between_1_and_5",
            "\"difficulty\" BETWEEN 1 AND 5");
        table.HasCheckConstraint(
            "ck_activities_estimated_duration_between_1_and_1440",
            "\"estimated_duration_minutes\" IS NULL OR \"estimated_duration_minutes\" BETWEEN 1 AND 1440");
        table.HasCheckConstraint(
            "ck_activities_xp_reward_between_1_and_100",
            "\"xp_reward\" BETWEEN 1 AND 100");
    }

    private static void ConfigureRecurrenceChecks(TableBuilder<Activity> table)
    {
        table.HasCheckConstraint(
            "ck_activities_recurrence_type",
            "\"recurrence_type\" IN ('None', 'Daily', 'Weekly', 'Monthly')");
        table.HasCheckConstraint(
            "ck_activities_recurrence_days_bitmask",
            "\"recurrence_days_of_week\" = 0 OR \"recurrence_days_of_week\" BETWEEN 1 AND 127");
        table.HasCheckConstraint(
            "ck_activities_recurrence_day_of_month",
            "\"recurrence_day_of_month\" IS NULL OR \"recurrence_day_of_month\" BETWEEN 1 AND 31");
        table.HasCheckConstraint(
            "ck_activities_recurrence_end_after_start",
            "\"recurrence_end_date\" IS NULL OR \"recurrence_end_date\" >= \"recurrence_start_date\"");
        table.HasCheckConstraint(
            "ck_activities_recurrence_consistency",
            "(\"recurrence_type\" = 'Weekly' AND \"recurrence_days_of_week\" BETWEEN 1 AND 127 AND \"recurrence_day_of_month\" IS NULL) OR " +
            "(\"recurrence_type\" = 'Monthly' AND \"recurrence_day_of_month\" IS NOT NULL AND \"recurrence_days_of_week\" = 0) OR " +
            "(\"recurrence_type\" IN ('None', 'Daily') AND \"recurrence_days_of_week\" = 0 AND \"recurrence_day_of_month\" IS NULL)");
        table.HasCheckConstraint(
            "ck_activities_none_recurrence_has_no_end",
            "\"recurrence_type\" <> 'None' OR \"recurrence_end_date\" IS NULL");
    }

    private static void ConfigureStatusChecks(TableBuilder<Activity> table)
    {
        table.HasCheckConstraint(
            "ck_activities_archived_at_matches_status",
            "(\"status\" = 'Archived' AND \"archived_at\" IS NOT NULL) OR (\"status\" <> 'Archived' AND \"archived_at\" IS NULL)");
        table.HasCheckConstraint(
            "ck_activities_status",
            "\"status\" IN ('None', 'Active', 'Archived')");
    }

    private static void ConfigureProperties(EntityTypeBuilder<Activity> builder)
    {
        builder.HasKey(activity => activity.Id);
        builder.Property(activity => activity.Id).ValueGeneratedNever();
        builder.Property(activity => activity.OwnerUserId).IsRequired(false);
        builder.Property(activity => activity.GroupId).HasColumnName("group_id").IsRequired(false);
        builder.Property(activity => activity.CreatedByUserId).IsRequired();
        builder.Property(activity => activity.Title).HasMaxLength(100).IsRequired();
        builder.Property(activity => activity.Description).HasMaxLength(1000);
        builder.Property(activity => activity.Category)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(activity => activity.Weight)
            .HasConversion(weight => (short)weight.Value, value => Weight.Create(value))
            .HasColumnType("smallint")
            .IsRequired();
        builder.Property(activity => activity.Difficulty)
            .HasConversion(difficulty => (short)difficulty.Value, value => Difficulty.Create(value))
            .HasColumnType("smallint")
            .IsRequired();
        builder.Property(activity => activity.EstimatedDurationMinutes);
        builder.Property(activity => activity.XpReward).IsRequired();
        builder.Property(activity => activity.Status)
            .HasConversion<string>()
            .HasMaxLength(10)
            .HasDefaultValue(ActivityStatus.Active)
            .HasSentinel((ActivityStatus)(-1))
            .IsRequired();
        builder.Property(activity => activity.CreatedAt).IsRequired();
        builder.Property(activity => activity.UpdatedAt).IsRequired();
        builder.Property(activity => activity.ArchivedAt);
    }

    private static void ConfigureIndexes(EntityTypeBuilder<Activity> builder)
    {
        builder.HasIndex(activity => new { activity.OwnerUserId, activity.Status });
        builder.HasIndex(activity => new { activity.GroupId, activity.Status });
    }

    private static void ConfigureRelationships(EntityTypeBuilder<Activity> builder)
    {
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(activity => activity.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(activity => activity.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Group>()
            .WithMany()
            .HasForeignKey(activity => activity.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRecurrence(EntityTypeBuilder<Activity> builder)
    {
        builder.OwnsOne(activity => activity.RecurrenceRule, recurrence =>
        {
            ConfigureRecurrenceProperties(recurrence);
        });

#pragma warning disable CS0618
        builder.UseXminAsConcurrencyToken();
#pragma warning restore CS0618
    }

    private static void ConfigureRecurrenceProperties(
        OwnedNavigationBuilder<Activity, RecurrenceRule> recurrence)
    {
        recurrence.Property(rule => rule.Type)
            .HasColumnName("recurrence_type")
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();
        recurrence.Property(rule => rule.StartDate)
            .HasColumnName("recurrence_start_date")
            .IsRequired();
        recurrence.Property(rule => rule.EndDate)
            .HasColumnName("recurrence_end_date");
        recurrence.Property(rule => rule.DayOfMonth)
            .HasColumnName("recurrence_day_of_month")
            .HasColumnType("smallint");
        recurrence.Property(rule => rule.DaysOfWeek)
            .HasColumnName("recurrence_days_of_week")
            .HasColumnType("smallint")
            .HasConversion(
                days => days.IsDefaultOrEmpty ? (short)0 : RecurrenceBitmaskConverter.ToBitmask(days),
                mask => mask == 0
                    ? System.Collections.Immutable.ImmutableArray<DayOfWeek>.Empty
                    : RecurrenceBitmaskConverter.FromBitmask(mask))
            .Metadata.SetValueComparer(new ValueComparer<System.Collections.Immutable.ImmutableArray<DayOfWeek>>(
                (left, right) => left.SequenceEqual(right, EqualityComparer<DayOfWeek>.Default),
                value => value.Aggregate(0, static (hash, day) => HashCode.Combine(hash, day)),
                value => value));
    }
}
