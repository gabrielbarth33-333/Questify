using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data.Configurations;

public sealed class XpTransactionConfiguration : IEntityTypeConfiguration<XpTransaction>
{
    public void Configure(EntityTypeBuilder<XpTransaction> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexes(builder);
        ConfigureRelationships(builder);
    }

    private static void ConfigureTable(EntityTypeBuilder<XpTransaction> builder)
    {
        builder.ToTable("xp_transactions", table =>
        {
            table.HasCheckConstraint("ck_xp_transactions_amount_positive", "\"amount\" > 0");
            table.HasCheckConstraint(
                "ck_xp_transactions_type_source",
                "(\"type\" = 'ActivityCompletion' AND \"source_completion_id\" IS NOT NULL AND \"source_achievement_id\" IS NULL) OR " +
                "(\"type\" = 'AchievementReward' AND \"source_achievement_id\" IS NOT NULL AND \"source_completion_id\" IS NULL)");
        });
    }

    private static void ConfigureProperties(EntityTypeBuilder<XpTransaction> builder)
    {
        builder.HasKey(transaction => transaction.Id);
        builder.Property(transaction => transaction.Id).ValueGeneratedNever();
        builder.Property(transaction => transaction.UserId).IsRequired();
        builder.Property(transaction => transaction.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(transaction => transaction.Amount).IsRequired();
        builder.Property(transaction => transaction.SourceCompletionId);
        builder.Property(transaction => transaction.SourceAchievementId);
        builder.Property(transaction => transaction.OccurredAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
    }

    private static void ConfigureIndexes(EntityTypeBuilder<XpTransaction> builder)
    {
        builder.HasIndex(transaction => new
        {
            transaction.UserId,
            transaction.OccurredAt
        }).IsDescending(false, true);
        builder.HasIndex(transaction => transaction.SourceCompletionId)
            .IsUnique()
            .HasFilter("\"source_completion_id\" IS NOT NULL");
        builder.HasIndex(transaction => new
        {
            transaction.UserId,
            transaction.SourceAchievementId
        })
            .IsUnique()
            .HasFilter("\"source_achievement_id\" IS NOT NULL");
    }

    private static void ConfigureRelationships(EntityTypeBuilder<XpTransaction> builder)
    {
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(transaction => transaction.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ActivityCompletion>()
            .WithMany()
            .HasForeignKey(transaction => transaction.SourceCompletionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
