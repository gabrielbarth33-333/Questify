using Microsoft.EntityFrameworkCore;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data;

public sealed class QuestifyDbContext(DbContextOptions<QuestifyDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserProgress> UserProgresses => Set<UserProgress>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuestifyDbContext).Assembly);
    }
}
