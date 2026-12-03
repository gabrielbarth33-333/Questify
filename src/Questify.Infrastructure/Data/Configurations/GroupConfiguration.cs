using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data.Configurations;

public sealed class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("groups");
        builder.HasKey(group => group.Id);
        builder.Property(group => group.Id).ValueGeneratedNever();
        builder.Property(group => group.Name)
            .HasMaxLength(60)
            .IsRequired();
        builder.Property(group => group.Description)
            .HasMaxLength(500);
        builder.Property(group => group.TimeZoneId)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(group => group.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(group => group.UpdatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(group => group.ArchivedAt)
            .HasColumnType("timestamp with time zone");

        builder.HasIndex(group => group.ArchivedAt);
    }
}
