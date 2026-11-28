using Questify.API.Extensions;
using Questify.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var repositoryRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
builder.Configuration
    .AddJsonFile(Path.Combine(repositoryRoot, "appsettings.json"), optional: true, reloadOnChange: false)
    .AddJsonFile(
        Path.Combine(repositoryRoot, $"appsettings.{builder.Environment.EnvironmentName}.json"),
        optional: true,
        reloadOnChange: false)
    .AddEnvironmentVariables();

builder.Services.AddQuestifyApiServices(builder.Configuration, builder.Environment);

var app = builder.Build();

if (app.Environment.IsDevelopment()
    || app.Environment.IsEnvironment("IntegrationTest")
    || app.Environment.IsEnvironment("IntegrationTests"))
{
    await app.Services.ApplyDatabaseMigrationsAsync();
}

app.UseQuestifyApiPipeline();

await app.RunAsync();

public partial class Program
{
    private Program()
    {
    }
}
