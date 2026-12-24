using System.CommandLine;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using AppUp;
using AppUp.Bitbucket;
using AppUp.Gitee;
using AppUp.GitHub;
using AppUp.GitLab;
using AppUp.GitVerse;
using AppUp.Sample;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var configOption = new Option<FileInfo?>("--config") { Description = "Path to appsettings.json or an appsettings.<Provider>.json file. Defaults to appsettings.json next to the executable." };

var rootCommand = new RootCommand("Interactive sample application that checks, downloads and applies AppUp updates.")
{
    configOption,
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

    ChangelogPanel.ConfigureConsole();
    using ServiceProvider services = BuildServices(configFile);
    UpdaterOptions options = services.GetRequiredService<IOptions<UpdaterOptions>>().Value;
    IUpdater updater = services.GetRequiredService<IUpdater>();

    Console.WriteLine("AppUp.Sample.V3");
    Console.WriteLine($"Architecture: OS {RuntimeInformation.OSArchitecture}, process {RuntimeInformation.ProcessArchitecture}");
    Console.WriteLine($"Current version: {options.CurrentVersion}");
    Console.WriteLine($"Update source: {options.Source.Kind}");
    Console.WriteLine("Commands: ⬆ u = check and update, 📋 c = show changelog, ℹ v = show version, 🚪 q = quit.");
    Console.WriteLine();

    UpdateCheckResult startup = await updater.CheckForUpdatesAsync(cancellationToken);
    PrintCheck(startup, options.CurrentVersion);

    while (true)
    {
        Console.Write("> ");
        string? line = Console.ReadLine();
        if (line is null)
        {
            return 0;
        }

        switch (line.Trim().ToLowerInvariant())
        {
            case "q":
                Console.WriteLine("Bye.");
                return 0;

            case "c":
                await ShowChangelogAsync(updater, options, cancellationToken);
                break;

            case "v":
                Console.WriteLine($"Current version: {options.CurrentVersion}");
                break;

            case "u":
                bool applying = await HandleUpdateAsync(updater, options, cancellationToken);
                if (applying)
                {
                    return 0;
                }

                break;

            default:
                Console.WriteLine("Unknown command. Use 'u', 'c', 'v' or 'q'.");
                break;
        }
    }
});

return await rootCommand.Parse(args).InvokeAsync();

static ServiceProvider BuildServices(FileInfo configFile)
{
    IConfiguration configuration = new ConfigurationBuilder()
        .SetBasePath(configFile.Directory?.FullName ?? Directory.GetCurrentDirectory())
        .AddJsonFile(configFile.Name, optional: false, reloadOnChange: false)
        .Build();

    var services = new ServiceCollection();
    services.AddLogging(builder =>
    {
        builder.SetMinimumLevel(LogLevel.Warning);
        builder.AddSimpleConsole(o => o.SingleLine = true);
    });
    services.AddAppUp(configuration);
    services.AddAppUpGitHub(configuration);
    services.AddAppUpGitLab(configuration);
    services.AddAppUpBitbucket(configuration);
    services.AddAppUpGitVerse(configuration);
    services.AddAppUpGitee(configuration);
    return services.BuildServiceProvider();
}

static void PrintCheck(UpdateCheckResult result, string currentVersion)
{
    if (!result.Succeeded)
    {
        Console.WriteLine($"Update check failed: {result.Message}");
        return;
    }

    if (result.LatestRelease is null)
    {
        Console.WriteLine("No applicable release found.");
        return;
    }

    string status = result.IsUpdateAvailable ? "UPDATE AVAILABLE" : "UP TO DATE";
    Console.WriteLine($"[{status}] latest: {result.LatestRelease.TagName}, current: {currentVersion}");

    if (!string.IsNullOrWhiteSpace(result.LatestRelease.Body))
    {
        int newline = result.LatestRelease.Body.IndexOfAny(['\r', '\n']);
        Console.WriteLine($"notes: {(newline >= 0 ? result.LatestRelease.Body[..newline] : result.LatestRelease.Body)}");
    }
}

static async Task ShowChangelogAsync(IUpdater updater, UpdaterOptions options, CancellationToken cancellationToken)
{
    ChangelogResult changelog = await updater.GetChangelogAsync(cancellationToken);
    Console.WriteLine(ChangelogPanel.Render(changelog, options.CurrentVersion, width: ChangelogPanel.ConsoleWidth()));
}

static async Task<bool> HandleUpdateAsync(IUpdater updater, UpdaterOptions options, CancellationToken cancellationToken)
{
    UpdateCheckResult check = await updater.CheckForUpdatesAsync(cancellationToken);
    PrintCheck(check, options.CurrentVersion);

    if (!check.Succeeded || check.LatestRelease is null)
    {
        return false;
    }

    if (!check.IsUpdateAvailable)
    {
        Console.WriteLine("No update is available yet.");
        return false;
    }

    ChangelogResult changelog = await updater.GetChangelogAsync(cancellationToken);
    Console.WriteLine();
    Console.WriteLine(ChangelogPanel.Render(changelog, options.CurrentVersion, check.LatestRelease.TagName, ChangelogPanel.ConsoleWidth()));
    Console.WriteLine();

    Console.Write($"⬇ Update to {check.LatestRelease.TagName}? [y/N] ");
    string? answer = Console.ReadLine();
    if (!string.Equals(answer?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("Cancelled.");
        return false;
    }

    DownloadResult download = await updater.DownloadLatestAsync(null, null, cancellationToken);
    if (!download.Succeeded)
    {
        Console.WriteLine($"Download failed: {download.Error}");
        return false;
    }

    string stagingPath = Path.Combine(Path.GetTempPath(), $"AppUp-{Guid.NewGuid():N}");
    Directory.CreateDirectory(stagingPath);
    ZipFile.ExtractToDirectory(download.FilePath!, stagingPath, overwriteFiles: true);

    string appDirectory = options.ApplicationDirectory
        ?? Path.GetDirectoryName(Environment.ProcessPath)
        ?? AppContext.BaseDirectory;
    string mainExecutable = options.MainExecutablePath
        ?? Environment.ProcessPath
        ?? Path.Combine(appDirectory, "AppUp.Sample.V3.exe");

    ScheduleApply(stagingPath, appDirectory, mainExecutable);
    Console.WriteLine($"Update {check.LatestRelease.TagName} downloaded. The application will restart to apply it.");
    return true;
}

static void ScheduleApply(string stagingPath, string appDirectory, string mainExecutable)
{
    string executableName = Path.GetFileName(mainExecutable);
    string helperPath = Path.Combine(Path.GetTempPath(), $"AppUp-apply-{Guid.NewGuid():N}.cmd");
    string script =
        "@echo off\r\n" +
        $"set \"EXE={executableName}\"\r\n" +
        ":WAIT\r\n" +
        $"tasklist /FI \"IMAGENAME eq %EXE%\" | find /I \"%EXE%\" >nul\r\n" +
        "if not errorlevel 1 goto WAIT\r\n" +
        $"xcopy \"{stagingPath}\\*\" \"{appDirectory}\\\" /E /I /Y >nul\r\n" +
        $"start \"\" \"{Path.Combine(appDirectory, executableName)}\"\r\n" +
        "del \"%~f0\" >nul 2>&1\r\n";

    File.WriteAllText(helperPath, script, System.Text.Encoding.Default);
    Process.Start(new ProcessStartInfo
    {
        FileName = "cmd.exe",
        Arguments = $"/c start \"\" /min \"{helperPath}\"",
        UseShellExecute = false,
        CreateNoWindow = true,
        WindowStyle = ProcessWindowStyle.Hidden,
    });
}
