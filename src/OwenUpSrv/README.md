# OwenUpSrv OwnHub integration sample

This folder contains two projects for testing `AppUp.OwnHubMiddleware` and `AppUp.OwnHub` together:

- `OwenUpSrv.Server` — self-hosted ASP.NET Core server (Kestrel) that registers
  `AppUp.OwnHubMiddleware` and exposes the release API at `/appup/api`.
- `OwenUpSrv.Client` — console client that uses `AddAppUp` and `AddAppUpOwnHub` to check for
  updates, list releases, show changelogs and download assets with SHA-256 verification.

The projects reference the sibling `AppUp` repository projects (`src/AppUp.OwnHubMiddleware` and
`src/AppUp.OwnHub`), so they test the current source without waiting for a NuGet release.

## Prerequisites

- .NET 10 SDK.
- An `AppUp` checkout next to this repository (for example `..\..\..\..\AppUp`). Pass
  `-p:AppUpRoot=<path-to-AppUp-repo>` to `dotnet build`/`dotnet run` if it is located elsewhere.

## Run the server

```
dotnet run --project src\OwenUpSrv\OwenUpSrv.Server\OwenUpSrv.Server.csproj -c Release
```

The server listens on `http://127.0.0.1:5055` and stores releases in `appup-releases` under the
content root. On startup, `SampleReleaseSeeder` publishes sample versions `1.0.0` and `1.1.0` with
`myapp-<version>-win-x64.zip` assets through the middleware REST API when storage is empty. Set
`OwnHubMiddleware:SeedSampleData` to `false` in `appsettings.json` to skip seeding.

Server settings (`OwenUpSrv.Server/appsettings.json`):

| Key | Default | Description |
|---|---|---|
| `Urls` | `http://127.0.0.1:5055` | Kestrel listen address. |
| `OwnHubMiddleware:RoutePrefix` | `/appup/api` | Base path of the OwnHub REST API. |
| `OwnHubMiddleware:StoragePath` | `appup-releases` | Release storage folder. |
| `OwnHubMiddleware:SeedSampleData` | `true` | Publish sample releases when storage is empty. |

## Run the client

With the server running, in another terminal:

```
dotnet run --project src\OwenUpSrv\OwenUpSrv.Client\OwenUpSrv.Client.csproj -c Release -- --list --changelog --download artifacts\myapp-1.1.0-win-x64.zip
```

Client options:

- `--config <path>` — configuration file; defaults to `appsettings.json` next to the executable.
- `--base-url <url>` — overrides `Updater:Source:BaseUrl`.
- `--list` — prints every release and asset returned by `GET /versions`.
- `--changelog` — prints releases newer than `Updater:CurrentVersion`.
- `--download <path>` — downloads the latest applicable asset and verifies its SHA-256 hash.

The client `appsettings.json` targets `http://127.0.0.1:5055/appup/api` with `CurrentVersion`
`1.0.0`, `AssetPrefix` `myapp` and `Rid` `win-x64`, so the seeded `1.1.0` release is reported as an
available update. Without `--download` the client only checks for updates and exits.

## Publish a release manually

Use the middleware REST API directly, for example:

```
curl -X POST http://127.0.0.1:5055/appup/api/versions ^
  -H "Content-Type: application/json" ^
  -d "{\"version\":\"1.2.0\",\"name\":\"MyApp 1.2.0\",\"changelog\":\"Release notes.\"}"

curl -X POST http://127.0.0.1:5055/appup/api/versions/1.2.0/assets/myapp-1.2.0-win-x64.zip ^
  -H "Content-Type: application/zip" ^
  --data-binary @myapp-1.2.0-win-x64.zip
```

See the [OwnHub middleware](https://github.com/LyuVV/AppUp/blob/main/docs/ownhub-middleware.md) and
[OwnHub client](https://github.com/LyuVV/AppUp/blob/main/docs/ownhub-client.md) documentation for the
full API and configuration reference.
