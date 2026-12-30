# AppUp.Sample

An interactive sample application demonstrating the [AppUp](https://github.com/LyuVV/AppUp) library
([NuGet package](https://www.nuget.org/packages/AppUp)): it checks for updates on startup and can
download, install and restart itself. The repository keeps examples for both AppUp 2.x and 3.x.

## Project layout

- `src/AppUp.Sample` — the AppUp 2.x sample application referencing the `AppUp` 2.1.0 NuGet package
  (GitHub source built into the core package). This is the project published by the release workflow.
- `src/AppUp.Sample.V3` — the AppUp 3.x sample application referencing the `AppUp` 3.0.0 core
  package and all provider packages (`AppUp.GitHub`, `AppUp.GitLab`, `AppUp.Bitbucket`,
  `AppUp.GitVerse`, `AppUp.Gitee`) 3.0.0. It registers every provider and includes per-provider
  `appsettings.<Provider>.json` configurations.
- `src/AppUp.Sample.LocalDll` — a standalone copy of the sample application that references the
  local `AppUp.dll` and `AppUp.GitHub.dll` through assembly references instead of NuGet. It has its
  own `appsettings.json` (tag prefix `sample.LocalDll-`) and is intended for testing local changes
  to the [AppUp](https://github.com/LyuVV/AppUp) library without publishing a new NuGet package. It
  is not built by the release workflow.
- `src/OwenUpSrv` — an OwnHub integration sample with two projects: `OwenUpSrv.Server` (self-hosted
  ASP.NET Core server using `AppUp.OwnHubMiddleware`) and `OwenUpSrv.Client` (console client using
  `AppUp.OwnHub`). Both reference the sibling `AppUp` repository projects instead of NuGet packages.
  See `src/OwenUpSrv/README.md` for run commands and options.
- `src/Shared/ChangelogPanel.cs` — the icon-first console changelog panel shared by the sample
  applications.

## Behavior

- On startup the application prints its architecture and checks the version source, printing whether
  an update is available.
- Then it runs an interactive command loop:
  - `u` — checks for updates again; if a newer release exists it shows the changelog panel with the
    notes of every release between the installed and latest version, asks for confirmation,
    downloads the package, extracts it and schedules an in-place install. The application then exits
    and is restarted with the new version by a small detached helper.
  - `c` — shows the changelog panel on demand for all releases newer than the installed version.
  - `v` — prints the current version.
  - `q` — quits.

The changelog panel uses icons for update status, release headings and the update prompt, wraps long
release notes to the console width and converts Markdown notes to readable plain text with
`ChangelogFormatter.ToPlainText`.

Settings are read from `appsettings.json` (the `Updater:` section). The default configuration checks
`LyuVV/TestAppReleases` for releases tagged `sample-<version>` with an asset named
`sample-<version>-win-<rid>.zip`. The `<rid>` is auto-detected from the process architecture
(`win-x64`, `win-x86`, `win-arm64` or `win-arm`) and can be overridden with `Updater:Rid`.

## Documentation

Detailed guides for configuring repositories, release feeds and CI/CD are maintained in the AppUp
repository:

- [Documentation index](https://github.com/LyuVV/AppUp/blob/main/docs/README.md)
- [Releases in a shared release repository](https://github.com/LyuVV/AppUp/blob/main/docs/shared-release-repository.md) — the setup used by this sample
- [Releases in the application repository](https://github.com/LyuVV/AppUp/blob/main/docs/own-repository.md)
- [Configuration reference](https://github.com/LyuVV/AppUp/blob/main/docs/configuration.md)
- [Update providers](https://github.com/LyuVV/AppUp/blob/main/docs/providers.md)
- [HTTP manifest source](https://github.com/LyuVV/AppUp/blob/main/docs/manifest-source.md)
- [Troubleshooting](https://github.com/LyuVV/AppUp/blob/main/docs/troubleshooting.md)

## Run

Run the executable directly (not via `dotnet AppUp.Sample.dll` or `dotnet AppUp.Sample.V3.dll`,
otherwise the process name used by the update helper does not match). From the repository root:

### AppUp 2.x sample

```
dotnet publish src/AppUp.Sample/AppUp.Sample.csproj -c Release -o publish
.\publish\AppUp.Sample.exe
```

### AppUp 3.x sample

```
dotnet publish src/AppUp.Sample.V3/AppUp.Sample.V3.csproj -c Release -o publish-v3
.\publish-v3\AppUp.Sample.V3.exe
```

The 3.x sample requires the `AppUp` and provider NuGet packages `3.0.0` to be published. Until
then, use `src/AppUp.Sample.LocalDll` with a local AppUp build.

#### Provider configurations

All providers are registered by the 3.x sample; `Updater:Source:Kind` selects the active one.
The project ships one configuration file per provider:

| Provider | `Source:Kind` | Configuration file | Token environment variable |
|---|---|---|---|
| GitHub | `GitHub` | `appsettings.json` | `APPUP_GITHUB_TOKEN` |
| GitLab | `GitLab` | `appsettings.GitLab.json` | `APPUP_GITLAB_TOKEN` |
| Bitbucket Cloud | `Bitbucket` | `appsettings.Bitbucket.json` | `APPUP_BITBUCKET_TOKEN` |
| GitVerse | `GitVerse` | `appsettings.GitVerse.json` | `APPUP_GITVERSE_TOKEN` (required) |
| Gitee | `Gitee` | `appsettings.Gitee.json` | `APPUP_GITEE_TOKEN` |
| HTTP manifest | `Manifest` | `appsettings.Manifest.json` | none |

Run the published application with the configuration for the provider you need, for example:

```
.\publish-v3\AppUp.Sample.V3.exe --config .\publish-v3\appsettings.GitLab.json
```

Or from source:

```
dotnet run --project src\AppUp.Sample.V3\AppUp.Sample.V3.csproj -c Release -- --config src\AppUp.Sample.V3\appsettings.Gitee.json
```

Replace the placeholder repository values (`group/project`, `my-workspace`, `my-org`, etc.) and
`ManifestUrl` in the provider configurations with your own. GitHub uses the existing public
`LyuVV/TestAppReleases` feed by default. Bitbucket supports Bitbucket Cloud only; set
`Source:Username` in `appsettings.Bitbucket.json` to use Basic authentication instead of Bearer.
GitVerse requires a token even for public repositories. See
[Update providers](https://github.com/LyuVV/AppUp/blob/main/docs/providers.md) for all provider
options and limitations.

`TestAppReleases` is public, so no token is needed. For private repositories set the
`APPUP_GITHUB_TOKEN` environment variable (the library never reads the global `GITHUB_TOKEN`).

### OwnHub middleware + client sample

The `src/OwenUpSrv` sample starts a local OwnHub middleware server and checks it with the OwnHub
client. It references the `AppUp.OwnHubMiddleware` and `AppUp.OwnHub` projects from a sibling `AppUp`
checkout, so no NuGet packages are required (use `-p:AppUpRoot=<path>` if the checkout is elsewhere).

Start the server (seeds `1.0.0` and `1.1.0` sample releases on first run):

```
dotnet run --project src\OwenUpSrv\OwenUpSrv.Server\OwenUpSrv.Server.csproj -c Release
```

In another terminal, run the client:

```
dotnet run --project src\OwenUpSrv\OwenUpSrv.Client\OwenUpSrv.Client.csproj -c Release -- --list --changelog --download artifacts\myapp-1.1.0-win-x64.zip
```

See [src/OwenUpSrv/README.md](src/OwenUpSrv/README.md) for configuration and options.

### Testing a local AppUp.dll

Build the `AppUp` core and GitHub provider from the sibling repository in Release configuration,
then run the local DLL test application:

```
dotnet build ..\AppUp\src\AppUp\AppUp.csproj -c Release
dotnet build ..\AppUp\src\AppUp.GitHub\AppUp.GitHub.csproj -c Release
dotnet run --project src\AppUp.Sample.LocalDll\AppUp.Sample.LocalDll.csproj -c Release
```

By default the project resolves the assemblies at
`..\..\..\AppUp\src\AppUp\bin\<Configuration>\net8.0\AppUp.dll` and
`..\..\..\AppUp\src\AppUp.GitHub\bin\<Configuration>\net8.0\AppUp.GitHub.dll` relative to the
project directory (a sibling `AppUp` checkout). To use different builds, pass
`-p:AppUpDllPath=<path-to-AppUp.dll>` and `-p:AppUpGitHubDllPath=<path-to-AppUp.GitHub.dll>` to
`dotnet build`/`dotnet run`. The build fails with an explicit message when a DLL is missing.

The local application has its own `appsettings.json` with `CurrentVersion` `1.1.0` and tag prefix
`sample.LocalDll-`, so it can be tested against a separate release feed without changing the main
sample configuration.

## Publishing updates

The repository contains a GitHub Actions workflow (`.github/workflows/publish-release.yml`) that
publishes the AppUp 2.x sample (`src/AppUp.Sample`; the 3.x sample is not included yet):

1. Builds the application for `win-x64` and `win-x86` (`dotnet publish -r <rid>`).
2. Writes the published version into each `appsettings.json`. The RID is detected at run time from
   the process architecture.
3. Packages the outputs as `sample-<version>-win-x64.zip` and `sample-<version>-win-x86.zip`.
4. Creates identical releases `sample-<version>` in both `LyuVV/TestAppReleases` (public, with the
   `RELEASE_REPO_TOKEN` fine-grained secret) and in this repository; if the release already exists the
   archives are re-uploaded. The app config points at `LyuVV/TestAppReleases`.

The workflow runs automatically whenever a tag matching `sample-*` is pushed:

```
git tag sample-1.0.3
git push origin sample-1.0.3
```

It can also be triggered manually from the Actions tab (input `version: 1.0.3`).

## Requirements

- .NET 10 SDK.
- For `src/AppUp.Sample`: the [AppUp](https://www.nuget.org/packages/AppUp) NuGet package `2.1.0`
  (includes `GetChangelogAsync` and `ChangelogFormatter`).
- For `src/AppUp.Sample.V3`: the `AppUp` core package and all provider packages (`AppUp.GitHub`,
  `AppUp.GitLab`, `AppUp.Bitbucket`, `AppUp.GitVerse`, `AppUp.Gitee`) `3.0.0`.
- For `src/AppUp.Sample.LocalDll`: local Release builds of `AppUp.dll` and `AppUp.GitHub.dll`.
- For `src/OwenUpSrv`: a sibling `AppUp` repository checkout containing `src/AppUp.OwnHub` and
  `src/AppUp.OwnHubMiddleware` (override the path with `-p:AppUpRoot=<path>`).
