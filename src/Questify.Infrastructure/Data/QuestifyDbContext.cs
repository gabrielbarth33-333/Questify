using Microsoft.EntityFrameworkCore;

namespace Questify.Infrastructure.Data;

public sealed class QuestifyDbContext(DbContextOptions<QuestifyDbContext> options)
    : DbContext(options)
{
}
