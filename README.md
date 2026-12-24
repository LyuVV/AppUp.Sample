# AppUp.Sample

An interactive sample application demonstrating the [AppUp](https://github.com/LyuVV/AppUp) library
([NuGet package](https://www.nuget.org/packages/AppUp)): it checks for updates on startup and can
download, install and restart itself.

## Project layout

- `src/AppUp.Sample` — the sample application referencing the `AppUp` NuGet package. This is the
  project published by the release workflow.
- `src/AppUp.Sample.LocalDll` — a standalone copy of the sample application that references a local
  `AppUp.dll` through an assembly reference instead of NuGet. It has its own `appsettings.json`
  (tag prefix `sample.LocalDll-`) and is intended for testing local changes to the
  [AppUp](https://github.com/LyuVV/AppUp) library without publishing a new NuGet package. It is not
  built by the release workflow.
- `src/Shared/ChangelogPanel.cs` — the icon-first console changelog panel shared by both sample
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
- [HTTP manifest source](https://github.com/LyuVV/AppUp/blob/main/docs/manifest-source.md)
- [Troubleshooting](https://github.com/LyuVV/AppUp/blob/main/docs/troubleshooting.md)

## Run

Run the executable directly (not via `dotnet AppUp.Sample.dll`, otherwise the process name used
by the update helper does not match). From the repository root:

```
dotnet publish src/AppUp.Sample/AppUp.Sample.csproj -c Release -o publish
.\publish\AppUp.Sample.exe
```

`TestAppReleases` is public, so no token is needed. For private repositories set the
`APPUP_GITHUB_TOKEN` environment variable (the library never reads the global `GITHUB_TOKEN`).

### Testing a local AppUp.dll

Build the `AppUp` library from the sibling repository in Release configuration, then run the local
DLL test application:

```
dotnet build ..\AppUp\src\AppUp\AppUp.csproj -c Release
dotnet run --project src\AppUp.Sample.LocalDll\AppUp.Sample.LocalDll.csproj -c Release
```

By default the project resolves the assembly at
`..\..\..\AppUp\src\AppUp\bin\<Configuration>\net8.0\AppUp.dll` relative to the project directory
(a sibling `AppUp` checkout). To use a different build, pass
`-p:AppUpDllPath=<path-to-AppUp.dll>` to `dotnet build`/`dotnet run`. The build fails with an
explicit message when the DLL is missing.

The local application has its own `appsettings.json` with `CurrentVersion` `1.1.0` and tag prefix
`sample.LocalDll-`, so it can be tested against a separate release feed without changing the main
sample configuration.

## Publishing updates

The repository contains a GitHub Actions workflow (`.github/workflows/publish-release.yml`) that:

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
- The [AppUp](https://www.nuget.org/packages/AppUp) NuGet package `2.1.0` (restored automatically,
  includes `GetChangelogAsync` and `ChangelogFormatter`) for `src/AppUp.Sample`; a local build of
  `AppUp.dll` for `src/AppUp.Sample.LocalDll`.
