using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_username_format", "\"username\" ~ '^[a-z0-9_.]{3,30}$'");
            table.HasCheckConstraint("ck_users_email_lowercase", "\"email\" = lower(\"email\")");
            table.HasCheckConstraint("ck_users_username_lowercase", "\"username\" = lower(\"username\")");
        });

        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id)
            .ValueGeneratedNever();

        ConfigureProperties(builder);
        ConfigureIndexes(builder);
    }

    private static void ConfigureProperties(EntityTypeBuilder<User> builder)
    {
        builder.Property(user => user.Email).HasMaxLength(254).IsRequired();
        builder.Property(user => user.Username).HasMaxLength(30).IsRequired();
        builder.Property(user => user.DisplayName).HasMaxLength(60).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(200).IsRequired();
        builder.Property(user => user.TimeZoneId).HasMaxLength(64).HasDefaultValue("America/Sao_Paulo").IsRequired();
        builder.Property(user => user.CreatedAt).IsRequired();
        builder.Property(user => user.UpdatedAt).IsRequired();
    }

    private static void ConfigureIndexes(EntityTypeBuilder<User> builder)
    {
        builder.HasIndex(user => user.Email)
            .IsUnique();

        builder.HasIndex(user => user.Username)
            .IsUnique();
    }
}
