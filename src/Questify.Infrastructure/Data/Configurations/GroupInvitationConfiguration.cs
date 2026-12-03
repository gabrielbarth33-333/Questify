using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data.Configurations;

public sealed class GroupInvitationConfiguration : IEntityTypeConfiguration<GroupInvitation>
{
    public void Configure(EntityTypeBuilder<GroupInvitation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexes(builder);
        ConfigureRelationships(builder);
    }

    private static void ConfigureTable(EntityTypeBuilder<GroupInvitation> builder)
    {
        builder.ToTable("group_invitations");
    }

    private static void ConfigureProperties(EntityTypeBuilder<GroupInvitation> builder)
    {
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).ValueGeneratedNever();
        builder.Property(invitation => invitation.Status)
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(invitation => invitation.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(invitation => invitation.ExpiresAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(invitation => invitation.RespondedAt)
            .HasColumnType("timestamp with time zone");
    }

    private static void ConfigureIndexes(EntityTypeBuilder<GroupInvitation> builder)
    {
        builder.HasIndex(invitation => new { invitation.GroupId, invitation.InvitedUserId })
            .IsUnique()
            .HasFilter("\"status\" = 'Pending'");
    }

    private static void ConfigureRelationships(EntityTypeBuilder<GroupInvitation> builder)
    {
        builder.HasOne<Group>()
            .WithMany()
            .HasForeignKey(invitation => invitation.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.InvitedUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.InvitedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
