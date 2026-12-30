using System.CommandLine;
using AppUp;
using AppUp.OwnHub;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var configOption = new Option<FileInfo?>("--config")
{
    Description = "Path to appsettings.json. Defaults to the file next to the executable.",
};
var baseUrlOption = new Option<string?>("--base-url")
{
    Description = "Override Updater:Source:BaseUrl, for example http://127.0.0.1:5055/appup/api.",
};
var listOption = new Option<bool>("--list")
{
    Description = "List every release and asset returned by the OwnHub source.",
};
var changelogOption = new Option<bool>("--changelog")
{
    Description = "Show releases newer than CurrentVersion.",
};
var downloadOption = new Option<FileInfo?>("--download")
{
    Description = "Download the latest applicable asset to this file path.",
};

var rootCommand = new RootCommand("Console client that checks, lists, shows changelogs and downloads updates from OwnHub.")
{
    configOption,
    baseUrlOption,
    listOption,
    changelogOption,
    downloadOption,
};

rootCommand.SetAction(async (parseResult, cancellationToken) =>
{
    FileInfo configFile = parseResult.GetValue(configOption)
        ?? new FileInfo(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));

    if (!configFile.Exists)
    {
        Console.Error.WriteLine($"Configuration file not found: {configFile.FullName}");
        return 1;
    }

    string? baseUrl = parseResult.GetValue(baseUrlOption);
    using ServiceProvider services = BuildServices(configFile, baseUrl);
    UpdaterOptions options = services.GetRequiredService<IOptions<UpdaterOptions>>().Value;
    OwnHubUpdateOptions ownHubOptions = services.GetRequiredService<IOptions<OwnHubUpdateOptions>>().Value;
    IUpdater updater = services.GetRequiredService<IUpdater>();
    IUpdateSource source = services.GetRequiredService<IUpdateSource>();

    Console.WriteLine("OwenUpSrv.Client");
    Console.WriteLine($"Current version: {options.CurrentVersion}");
    Console.WriteLine($"Update source: {options.Source.Kind} {ownHubOptions.BaseUrl}".TrimEnd());
    Console.WriteLine();

    if (parseResult.GetValue(listOption))
    {
        IReadOnlyList<ReleaseInfo> releases = await source.GetReleasesAsync(cancellationToken);
        Console.WriteLine($"Releases: {releases.Count}");
        foreach (ReleaseInfo release in releases)
        {
            string prerelease = release.IsPrerelease ? " (prerelease)" : string.Empty;
            Console.WriteLine($"  {release.TagName}{prerelease} - {release.Name ?? "(no name)"}");
            foreach (ReleaseAsset asset in release.Assets)
            {
                Console.WriteLine(
                    $"    {asset.Name} ({asset.Size} bytes, {asset.ContentType ?? "unknown type"}) {asset.DownloadUrl}");
                if (!string.IsNullOrWhiteSpace(asset.Sha256))
                {
                    Console.WriteLine($"      sha256: {asset.Sha256}");
                }
            }
        }

        Console.WriteLine();
    }

    UpdateCheckResult check = await updater.CheckForUpdatesAsync(cancellationToken);
    if (!check.Succeeded)
    {
        Console.Error.WriteLine($"Update check failed: {check.Message}");
        return 1;
    }

    if (check.LatestRelease is null)
    {
        Console.WriteLine("No applicable release found.");
    }
    else
    {
        string status = check.IsUpdateAvailable ? "UPDATE AVAILABLE" : "UP TO DATE";
        Console.WriteLine($"[{status}] latest: {check.LatestRelease.TagName}, current: {check.CurrentVersion}");
        if (!string.IsNullOrWhiteSpace(check.Message))
        {
            Console.WriteLine(check.Message);
        }
    }

    if (parseResult.GetValue(changelogOption))
    {
        ChangelogResult changelog = await updater.GetChangelogAsync(cancellationToken);
        Console.WriteLine();
        if (!changelog.Succeeded)
        {
            Console.Error.WriteLine($"Changelog failed: {changelog.Error}");
            return 1;
        }

        Console.WriteLine($"Changelog ({changelog.Entries.Count} release(s)):");
        foreach (ChangelogEntry entry in changelog.Entries)
        {
            Console.WriteLine($"--- {entry.TagName} {entry.Name}".TrimEnd());
            Console.WriteLine(ChangelogFormatter.ToPlainText(entry.Notes ?? string.Empty));
        }
    }

    FileInfo? downloadFile = parseResult.GetValue(downloadOption);
    if (downloadFile is not null)
    {
        string destination = downloadFile.FullName;
        string? directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        Console.WriteLine();
        Console.WriteLine($"Downloading latest asset to {destination}...");
        var progress = new Progress<double>(value => Console.Write($"\r  {value:P0}"));
        DownloadResult download = await updater.DownloadLatestAsync(destination, progress, cancellationToken);
        Console.WriteLine();
        if (!download.Succeeded)
        {
            Console.Error.WriteLine($"Download failed: {download.Error}");
            return 1;
        }

        Console.WriteLine($"Downloaded: {download.FilePath}");
        if (download.Update is not null)
        {
            Console.WriteLine($"Version: {download.Update.Release.TagName}, asset: {download.Update.Asset.Name}");
        }
    }

    return 0;
});

return await rootCommand.Parse(args).InvokeAsync();

static ServiceProvider BuildServices(FileInfo configFile, string? baseUrlOverride)
{
    IConfiguration configuration = new ConfigurationBuilder()
        .SetBasePath(configFile.Directory?.FullName ?? Directory.GetCurrentDirectory())
        .AddJsonFile(configFile.Name, optional: false, reloadOnChange: false)
        .Build();

    if (!string.IsNullOrWhiteSpace(baseUrlOverride))
    {
        configuration["Updater:Source:BaseUrl"] = baseUrlOverride;
    }

    var services = new ServiceCollection();
    services.AddLogging(builder =>
    {
        builder.SetMinimumLevel(LogLevel.Warning);
        builder.AddSimpleConsole(options => options.SingleLine = true);
    });
    services.AddAppUp(configuration);
    services.AddAppUpOwnHub(configuration);
    return services.BuildServiceProvider();
}
