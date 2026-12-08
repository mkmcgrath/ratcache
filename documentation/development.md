# ratcache development

How to run, test, deploy and contribute to ratcache. To use the live site, see the [README](../README.md).

## What you need

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (to run the server)
- Python 3.10 or newer (for the CLI; it has no other dependencies)
- Git
- [pipx](https://pipx.pypa.io/) (recommended for installing the CLI)

Check with `dotnet --list-sdks` and `python3 --version`.

Once these are installed, setting up takes a few minutes. On 2026-12-04 we timed a fresh clone, starting from an empty NuGet cache. Following these steps up to a CLI paste took about 1 minute, and running both test suites took another 35 seconds. Installing the .NET SDK itself is the slowest part.

## Run the server

```bash
git clone https://github.com/mkmcgrath/ratcache.git
cd ratcache

# One time: create the key that encrypts pastes. It's stored in your user
# profile, not in the repo. Don't lose it: pastes can't be read without it.
dotnet user-secrets set RatCache:EncryptionKey "$(openssl rand -base64 32)" --project src/RatCache.Web

dotnet run --project src/RatCache.Web --launch-profile http
```

Open <http://localhost:5097>. The database (`src/RatCache.Web/ratcache.db`) is created on first run. Delete it to start over.

Leave this terminal running and open a second one for the CLI. Install the CLI from your clone with `pipx install ./cli` (`pipx install --force ./cli` after pulling new code), or run it without installing: `cd cli && python3 -m ratcache ping`. The CLI talks to the live site by default, so run `export RATCACHE_URL=http://localhost:5097` in this terminal before using it with your local server.

## Admins

An admin can delete any paste through the API. Admins are set by username, in configuration, at startup:

```bash
dotnet user-secrets set "RatCache:AdminUsernames:0" "yourusername" --project src/RatCache.Web
```

Restart the app to apply it. On a server, set the environment variable `RatCache__AdminUsernames__0` instead. Anyone not listed is a normal user, and changing someone's role signs them out.

## Development

Run the tests from the repo root:

```bash
dotnet test                       # server tests
cd cli && python3 -m unittest     # CLI tests
```

Project layout:

```
src/RatCache.Web/     Blazor web app + API (.NET 10, SQLite via EF Core)
  Components/         pages, layout, shared components
  Controllers/        HTTP API used by the CLI
  Services/           business logic shared by pages and API
  Models/, Data/      database classes and DbContext
tests/RatCache.Tests/ xUnit tests
cli/                  Python command-line client
documentation/        SRS, spec, project skeleton
```

Troubleshooting:

- **Server won't start, "encryption key" error:** you skipped the `user-secrets set` step, or you're running without the launch profile. Use `--launch-profile http`, or set `ASPNETCORE_ENVIRONMENT=Development`.
- **Port 5097 in use:** stop the other copy (`pkill -x RatCache.Web`) or use `--urls http://localhost:PORT` with `--no-launch-profile`, and set `RATCACHE_URL` to match.
- **CLI says "could not reach http://…":** check the server is running with `ratcache ping`, and that `RATCACHE_URL` isn't pointing somewhere else.
- **CLI says your saved login was rejected:** the token was revoked or the database was reset. Run `ratcache login` again.

## Deployment

The live site (<https://ratcache.cloud>) runs on an UpCloud Linux server:

- **App:** a framework-dependent `dotnet publish` build, run as the systemd service `ratcache`. It listens only on `127.0.0.1`. The server has the .NET runtime but not the SDK, so build on your own machine and copy the output over:

  ```bash
  dotnet publish src/RatCache.Web -c Release -o publish
  # rsync publish/ to the server, swap it in, then: systemctl restart ratcache
  ```

- **Reverse proxy:** Caddy terminates HTTPS with an automatic Let's Encrypt certificate (TLS 1.2 or later), redirects HTTP to HTTPS, and forwards requests to the app. The app trusts `X-Forwarded-For` and `X-Forwarded-Proto` only from a proxy on the same machine. That is how the rate limiter sees each visitor's real IP address.
- **Configuration:** set these as environment variables in the service's environment file. Keep that file out of git and readable only by root.

  | Variable | What |
  |---|---|
  | `RatCache__EncryptionKey` | 32 random bytes, base64 (`openssl rand -base64 32`). Back it up separately: pastes can't be decrypted without it. |
  | `ConnectionStrings__Default` | `Data Source=/var/lib/ratcache/ratcache.db` (a fixed path outside the app folder, so a redeploy can't touch the data) |
  | `RatCache__AdminUsernames__0` | an admin's username (add `__1`, `__2`, … for more) |
  | `ASPNETCORE_URLS` | `http://127.0.0.1:<port>` the proxy forwards to |

- **Database:** migrations run automatically when the app starts. Back up the `.db` file before deploying a build that adds a migration.

## Contributing

1. Pick a requirement from the SRS ([`RatCache_SRS.docx`](RatCache_SRS.docx)) or the Jira board.
2. Branch off `main` (e.g. `feature/fr-2-6-delete-paste`).
3. Build it, then make sure `dotnet build` has 0 warnings and both test suites pass.
4. Open a pull request.

Before you start, read:

- [`RatCache_Starting_Point.docx`](../RatCache_Starting_Point.docx): how the project is set up and why
- [`AI_Help/corbin_blzr_starting_point.md`](AI_Help/corbin_blzr_starting_point.md): detailed conventions. Give this to your AI assistant if you want it to help.

Database changes (models, migrations): check with whoever is handling the DB first. Never commit `.db` files or secrets.

## Links

- Jira: <https://ratnest.atlassian.net/jira/software/projects/KAN/boards/2>
- Requirements: [`RatCache_SRS.docx`](RatCache_SRS.docx)
