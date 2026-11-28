using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Configurations;

public sealed class UserProgressConfiguration : IEntityTypeConfiguration<UserProgress>
{
    public void Configure(EntityTypeBuilder<UserProgress> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("user_progress", table =>
        {
            table.HasCheckConstraint("ck_user_progress_total_xp_non_negative", "\"total_xp\" >= 0");
            table.HasCheckConstraint("ck_user_progress_level_between_1_and_100", "\"level\" BETWEEN 1 AND 100");
            table.HasCheckConstraint("ck_user_progress_current_streak_non_negative", "\"current_streak\" >= 0");
            table.HasCheckConstraint(
                "ck_user_progress_longest_streak_greater_or_equal_current",
                "\"longest_streak\" >= \"current_streak\"");
        });

        builder.HasKey(progress => progress.UserId);
        ConfigureProperties(builder);

        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<UserProgress>(progress => progress.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureProperties(EntityTypeBuilder<UserProgress> builder)
    {
        builder.Property(progress => progress.UserId).ValueGeneratedNever();
        builder.Property(progress => progress.TotalXp).HasColumnType("bigint").HasDefaultValue(0L).IsRequired();
        builder.Property(progress => progress.Level).HasDefaultValue(1).IsRequired();
        builder.Property(progress => progress.CurrentStreak).HasDefaultValue(0).IsRequired();
        builder.Property(progress => progress.LongestStreak).HasDefaultValue(0).IsRequired();
        builder.Property(progress => progress.LastActiveDate);
        builder.Property(progress => progress.UpdatedAt).IsRequired();
    }
}
