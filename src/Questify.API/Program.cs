using Questify.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment()
    || app.Environment.IsEnvironment("IntegrationTest")
    || app.Environment.IsEnvironment("IntegrationTests"))
{
    await app.Services.ApplyDatabaseMigrationsAsync();
}

await app.RunAsync();

public partial class Program
{
    private Program()
    {
    }
}
