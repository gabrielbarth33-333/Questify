using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data.Configurations;

public sealed class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("group_members");
        builder.HasKey(member => new { member.GroupId, member.UserId });
        builder.Property(member => member.Role)
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(member => member.JoinedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(member => member.RemovedAt)
            .HasColumnType("timestamp with time zone");

        builder.HasIndex(member => new { member.GroupId, member.Role })
            .IsUnique()
            .HasFilter("\"role\" = 'Leader'");

        builder.HasOne<Group>()
            .WithMany()
            .HasForeignKey(member => member.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(member => member.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
