using AppUp.OwnHubMiddleware;
using OwenUpSrv.Server;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAppUpOwnHubMiddleware(builder.Configuration);

var app = builder.Build();

app.UseAppUpOwnHubMiddleware();

app.MapGet("/", () => Results.Text(
    "OwenUpSrv OwnHub server is running. API endpoints are under /appup/api (GET /versions, GET /latest).",
    "text/plain"));

await app.StartAsync();

try
{
    await SampleReleaseSeeder.SeedAsync(app);
}
catch (Exception exception)
{
    app.Logger.LogWarning(exception, "Sample release seeding failed.");
}

await app.WaitForShutdownAsync();
