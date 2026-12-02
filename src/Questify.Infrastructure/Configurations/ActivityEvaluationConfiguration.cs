using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Configurations;

public sealed class ActivityEvaluationConfiguration : IEntityTypeConfiguration<ActivityEvaluation>
{
    public void Configure(EntityTypeBuilder<ActivityEvaluation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexesAndRelationships(builder);
    }

    private static void ConfigureTable(EntityTypeBuilder<ActivityEvaluation> builder)
    {
        builder.ToTable("activity_evaluations", table =>
        {
            table.HasCheckConstraint(
                "ck_activity_evaluations_requested_weight_between_1_and_5",
                "\"requested_weight\" BETWEEN 1 AND 5");
            table.HasCheckConstraint(
                "ck_activity_evaluations_requested_difficulty_between_1_and_5",
                "\"requested_difficulty\" BETWEEN 1 AND 5");
            table.HasCheckConstraint(
                "ck_activity_evaluations_accepted_weight_between_1_and_5",
                "\"accepted_weight\" BETWEEN 1 AND 5");
            table.HasCheckConstraint(
                "ck_activity_evaluations_accepted_difficulty_between_1_and_5",
                "\"accepted_difficulty\" BETWEEN 1 AND 5");
            table.HasCheckConstraint(
                "ck_activity_evaluations_confidence_between_0_and_1",
                "\"confidence\" IS NULL OR \"confidence\" BETWEEN 0 AND 1");
            table.HasCheckConstraint(
                "ck_activity_evaluations_xp_reward_between_1_and_100",
                "\"xp_reward_calculated\" BETWEEN 1 AND 100");
        });
    }

    private static void ConfigureProperties(EntityTypeBuilder<ActivityEvaluation> builder)
    {
        builder.HasKey(evaluation => evaluation.Id);
        builder.Property(evaluation => evaluation.Id).ValueGeneratedNever();
        builder.Property<Guid>("ActivityId").IsRequired();
        builder.Property(evaluation => evaluation.RequestedWeight).HasColumnType("smallint").IsRequired();
        builder.Property(evaluation => evaluation.RequestedDifficulty).HasColumnType("smallint").IsRequired();
        builder.Property(evaluation => evaluation.AcceptedWeight).HasColumnType("smallint").IsRequired();
        builder.Property(evaluation => evaluation.AcceptedDifficulty).HasColumnType("smallint").IsRequired();
        builder.Property(evaluation => evaluation.WasAdjusted).IsRequired();
        builder.Property(evaluation => evaluation.Justification).HasMaxLength(500).IsRequired();
        builder.Property(evaluation => evaluation.Confidence).HasColumnType("numeric(3,2)");
        builder.Property(evaluation => evaluation.Provider).HasMaxLength(30).IsRequired();
        builder.Property(evaluation => evaluation.ModelId).HasMaxLength(100).IsRequired();
        builder.Property(evaluation => evaluation.CriteriaVersion).HasMaxLength(20).IsRequired();
        builder.Property(evaluation => evaluation.InputHash).HasColumnType("char(64)").IsRequired();
        builder.Property(evaluation => evaluation.XpRewardCalculated).IsRequired();
        builder.Property(evaluation => evaluation.CreatedAt).IsRequired();
    }

    private static void ConfigureIndexesAndRelationships(EntityTypeBuilder<ActivityEvaluation> builder)
    {
        builder.HasIndex("ActivityId", nameof(ActivityEvaluation.CreatedAt))
            .IsDescending(false, true);

        builder.HasOne<Activity>()
            .WithMany()
            .HasForeignKey("ActivityId")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
