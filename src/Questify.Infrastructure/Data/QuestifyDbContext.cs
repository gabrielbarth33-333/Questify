using Microsoft.EntityFrameworkCore;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Data;

public sealed class QuestifyDbContext(DbContextOptions<QuestifyDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserProgress> UserProgresses => Set<UserProgress>();

    public DbSet<Activity> Activities => Set<Activity>();

    public DbSet<ActivityEvaluation> ActivityEvaluations => Set<ActivityEvaluation>();

    public DbSet<ActivityCompletion> ActivityCompletions => Set<ActivityCompletion>();

    public DbSet<XpTransaction> XpTransactions => Set<XpTransaction>();

    public DbSet<Group> Groups => Set<Group>();

    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<GroupInvitation> GroupInvitations => Set<GroupInvitation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuestifyDbContext).Assembly);
    }
}
