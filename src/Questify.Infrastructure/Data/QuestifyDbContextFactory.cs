using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Questify.Infrastructure.Data;

public sealed class QuestifyDbContextFactory : IDesignTimeDbContextFactory<QuestifyDbContext>
{
    public QuestifyDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<QuestifyDbContext>();
        optionsBuilder
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .UseSnakeCaseNamingConvention();

        return new QuestifyDbContext(optionsBuilder.Options);
    }
}
