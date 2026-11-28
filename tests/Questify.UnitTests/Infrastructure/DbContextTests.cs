using Microsoft.EntityFrameworkCore;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class DbContextTests
{
    [Fact]
    public void QuestifyDbContext_CanBeConstructed()
    {
        var options = new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .Options;

        using var context = new QuestifyDbContext(options);
        Assert.NotNull(context);
    }
}
