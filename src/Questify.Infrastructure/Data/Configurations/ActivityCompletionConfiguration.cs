using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data.Configurations;

public sealed class ActivityCompletionConfiguration : IEntityTypeConfiguration<ActivityCompletion>
{
    public void Configure(EntityTypeBuilder<ActivityCompletion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexes(builder);
        ConfigureRelationships(builder);
    }

    private static void ConfigureTable(EntityTypeBuilder<ActivityCompletion> builder)
    {
        builder.ToTable("activity_completions", table =>
        {
            table.HasCheckConstraint(
                "ck_activity_completions_xp_awarded_non_negative",
                "\"xp_awarded\" >= 0");
            table.HasCheckConstraint(
                "ck_activity_completions_duration_snapshot_between_1_and_1440",
                "\"duration_minutes_snapshot\" IS NULL OR \"duration_minutes_snapshot\" BETWEEN 1 AND 1440");
            table.HasCheckConstraint(
                "ck_activity_completions_category",
                "\"category_snapshot\" IN ('None', 'Studies', 'Health', 'Work', 'Personal', 'Leisure', 'Other')");
        });
    }

    private static void ConfigureProperties(EntityTypeBuilder<ActivityCompletion> builder)
    {
        builder.HasKey(completion => completion.Id);
        builder.Property(completion => completion.Id).ValueGeneratedNever();
        builder.Property(completion => completion.ActivityId).IsRequired();
        builder.Property(completion => completion.UserId).IsRequired();
        builder.Property(completion => completion.OccurrenceDate).HasColumnType("date").IsRequired();
        builder.Property(completion => completion.CompletedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(completion => completion.CompletedOnLocalDate)
            .HasColumnType("date")
            .IsRequired();
        builder.Property(completion => completion.XpAwarded).IsRequired();
        builder.Property(completion => completion.DurationMinutesSnapshot);
        builder.Property(completion => completion.CategorySnapshot)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(completion => completion.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
    }

    private static void ConfigureIndexes(EntityTypeBuilder<ActivityCompletion> builder)
    {
        builder.HasIndex(completion => new
        {
            completion.ActivityId,
            completion.UserId,
            completion.OccurrenceDate
        }).IsUnique();
        builder.HasIndex(completion => new
        {
            completion.UserId,
            completion.CompletedOnLocalDate
        });
        builder.HasIndex(completion => new
        {
            completion.UserId,
            completion.CompletedAt
        }).IsDescending(false, true);
        builder.HasIndex(completion => new
        {
            completion.ActivityId,
            completion.OccurrenceDate
        });
    }

    private static void ConfigureRelationships(EntityTypeBuilder<ActivityCompletion> builder)
    {
        builder.HasOne<Activity>()
            .WithMany()
            .HasForeignKey(completion => completion.ActivityId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(completion => completion.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
