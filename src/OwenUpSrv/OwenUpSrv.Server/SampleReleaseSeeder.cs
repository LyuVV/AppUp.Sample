using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AppUp.OwnHubMiddleware;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;

namespace OwenUpSrv.Server;

internal static class SampleReleaseSeeder
{
    public static async Task SeedAsync(WebApplication app)
    {
        if (!app.Configuration.GetValue("OwnHubMiddleware:SeedSampleData", true))
        {
            return;
        }

        string? address = ResolveAddress(app);
        if (address is null)
        {
            app.Logger.LogWarning("No HTTP(S) server address was found; skipping sample release seeding.");
            return;
        }

        OwnHubMiddlewareOptions options = app.Services.GetRequiredService<IOptions<OwnHubMiddlewareOptions>>().Value;
        string routePrefix = "/" + (options.RoutePrefix ?? OwnHubMiddlewareOptions.DefaultRoutePrefix).Trim().Trim('/');
        Uri baseUri = new(address.TrimEnd('/') + routePrefix + "/");

        using var client = new HttpClient
        {
            BaseAddress = baseUri,
            Timeout = TimeSpan.FromSeconds(15),
        };

        using HttpResponseMessage listResponse = await client.GetAsync("versions");
        listResponse.EnsureSuccessStatusCode();
        using JsonDocument document = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        if (document.RootElement.ValueKind == JsonValueKind.Array
            && document.RootElement.GetArrayLength() > 0)
        {
            app.Logger.LogInformation("OwnHub storage already contains releases; skipping sample seeding.");
            return;
        }

        await CreateVersionAsync(client, "1.0.0", "MyApp 1.0.0", "Initial release.");
        await CreateVersionAsync(
            client,
            "1.1.0",
            "MyApp 1.1.0",
            "## Changes\n\n- Added update dialog.\n- Improved OwnHub integration.");
        await UploadAssetAsync(client, "1.0.0", "myapp-1.0.0-win-x64.zip", CreateSampleZip("1.0.0"));
        await UploadAssetAsync(client, "1.1.0", "myapp-1.1.0-win-x64.zip", CreateSampleZip("1.1.0"));

        app.Logger.LogInformation("Seeded sample releases 1.0.0 and 1.1.0 at {BaseUrl}.", baseUri);
    }

    private static string? ResolveAddress(WebApplication app)
    {
        IServer? server = app.Services.GetService<IServer>();
        IServerAddressesFeature? feature = server?.Features.Get<IServerAddressesFeature>();
        string? address = feature?.Addresses.FirstOrDefault(IsHttpAddress)
            ?? app.Urls.FirstOrDefault(IsHttpAddress);
        if (address is null)
        {
            return null;
        }

        return address
            .Replace("://0.0.0.0:", "://127.0.0.1:", StringComparison.Ordinal)
            .Replace("://[::]:", "://127.0.0.1:", StringComparison.Ordinal)
            .Replace("://+:", "://127.0.0.1:", StringComparison.Ordinal);
    }

    private static bool IsHttpAddress(string address) =>
        address.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || address.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static async Task CreateVersionAsync(
        HttpClient client,
        string version,
        string name,
        string changelog)
    {
        string json = JsonSerializer.Serialize(new
        {
            version,
            name,
            changelog,
            prerelease = false,
        });
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PostAsync("versions", content);
        response.EnsureSuccessStatusCode();
    }

    private static async Task UploadAssetAsync(
        HttpClient client,
        string version,
        string assetName,
        byte[] payload)
    {
        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        using HttpResponseMessage response = await client.PostAsync(
            $"versions/{Uri.EscapeDataString(version)}/assets/{Uri.EscapeDataString(assetName)}",
            content);
        response.EnsureSuccessStatusCode();
    }

    private static byte[] CreateSampleZip(string version)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry($"app-{version}/README.txt");
            using Stream entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream, Encoding.UTF8);
            writer.WriteLine($"MyApp {version} sample asset.");
        }

        return stream.ToArray();
    }
}
