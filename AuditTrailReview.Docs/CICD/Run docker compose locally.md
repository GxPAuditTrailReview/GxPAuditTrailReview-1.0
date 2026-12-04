# Run docker compose locally

These flavors are for evaluation and local development only. See [Deployment Options](../Tech/Deployment%20Options.md) for the other targets and the facts shared by all of them. For a server, see [Run docker compose on VPS](Run%20docker%20compose%20on%20VPS.md). For a step-by-step walkthrough with troubleshooting, see the blog article *Installing GxPAuditTrailReview on Docker Desktop* in `AuditTrailReview.Docs/Blog/`.

## Which flavor

Use the **PostgreSQL** flavor (`docker/docker-compose.postgres.yml`). It starts the WebApp, the Integration Hub API, the Worker Service, the MCP server, PostgreSQL and a nightly backup. The SQLite flavor (`docker/docker-compose.sqlite.yml`) is the WebApp only: there is no Worker, so uploads above 50 MB and every API upload stay `Queued`.

The data is disposable. There is no upgrade path between versions, because the schema is created from the EF Core model at first start (ADR-0009).

## Prerequisites

- Docker Desktop running (Windows with WSL2, or macOS), and Git.
- Free ports 8080, 8081, 8082 and 8443.
- Enough memory for Docker if you want to try large files (on WSL2, set `memory=` in `%UserProfile%\.wslconfig`, then `wsl --shutdown`).

## Steps

All commands run from the repository root.

### 1. Create `.env`

Compose reads `.env` from the repository root automatically. It is gitignored: never commit it. `.env.example` lists every variable.

PowerShell:

```powershell
$b = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
"ENCRYPTION_KEY=$([Convert]::ToBase64String($b))" | Out-File -Encoding ascii .env
Add-Content -Encoding ascii .env "POSTGRES_PASSWORD=<letters and digits only>"
Add-Content -Encoding ascii .env "SEED_ADMIN_EMAIL=<your e-mail>"
Add-Content -Encoding ascii .env "SEED_ADMIN_PASSWORD=<a strong password>"
Add-Content -Encoding ascii .env "POSTGRES_BIND=127.0.0.1"
```

bash: `printf 'ENCRYPTION_KEY=%s\n' "$(openssl rand -base64 32)" > .env`, then append the other lines with `echo ... >> .env`.

- `ENCRYPTION_KEY` must be identical for the WebApp, API, Worker and MCP server (one `.env` value feeds all four). Left empty, saving AI or SMTP secrets fails with a `500` and every API and MCP request is rejected with `401`. Keep a copy outside the repository: a lost key cannot be recovered.
- `POSTGRES_PASSWORD` is read only when PostgreSQL first creates its volume, and is embedded in a connection string, so use letters and digits only.
- `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` create the first Admin once, against an empty user table. The password needs upper case, lower case, a digit and a special character.
- `POSTGRES_BIND=127.0.0.1` keeps PostgreSQL reachable from this machine only.

Without a `.env` the stack still starts, with placeholder passwords and no encryption key. Do not do that on a networked machine.

### 2. Start

```bash
docker compose --project-directory . -f docker/docker-compose.postgres.yml -f docker/docker-compose.local-proxy.yml up --build -d
```

The first run builds four images, so allow several minutes. `docker ps` should show the services up, with `postgres` healthy.

### 3. Open `https://localhost:8443`

Use HTTPS on port **8443**, not `http://localhost:8080`. The WebApp marks its login and antiforgery cookies Secure-only, so over plain HTTP the login page fails with HTTP 500 (`AntiforgeryOptions.Cookie.SecurePolicy = Always, but the current request is not an SSL request`). `docker/docker-compose.local-proxy.yml` adds a Caddy reverse proxy that terminates HTTPS with a locally generated certificate and sends `X-Forwarded-Proto: https`. The WebApp trusts `X-Forwarded-*` only from `172.16.0.0/12` (override with `TRUSTED_PROXY_NETWORK` in `.env`), which covers Docker's default networks.

The browser warns that the certificate is not trusted, because it comes from Caddy's own local authority. To trust it permanently:

```bash
docker compose --project-directory . -f docker/docker-compose.postgres.yml -f docker/docker-compose.local-proxy.yml cp caddy:/data/caddy/pki/authorities/local/root.crt ./caddy-root.crt
```

then import `caddy-root.crt` into your trusted roots. Sign in with the `.env` seed account and change the password.

For a server, do not use this file: use a real reverse proxy with a real certificate (see the VPS page, section 6).

### 4. Generate API and MCP keys

There is no default key. As Admin, open Admin Panel > Settings > API (Integration Hub API, port 8081) or > MCP (MCP server, port 8082). The raw key is shown once. The two key pools are separate.

## Run from Docker Hub (no source code, no build)

If you only want to try the product, you do not need the repository. `docker/docker-compose.desktop-postgres.yml` is the same PostgreSQL stack (WebApp, API, MCP server, Worker, PostgreSQL, nightly backup) plus the Caddy HTTPS proxy, using prebuilt images from the public Docker Hub repository [`adrkrz/gxpaudittrailreview`](https://hub.docker.com/r/adrkrz/gxpaudittrailreview). The images are tagged by component and version: `webapp-1.0`, `api-1.0`, `mcp-1.0`, `worker-1.0` (and `<component>-latest`).

1. Install Docker Desktop and make sure ports 8443, 8081, 8082 and 5432 are free.
2. Create an empty folder and save `docker-compose.desktop-postgres.yml` into it (from the repository's `docker/` folder).
3. In the same folder create a `.env` file as in step 1 above (`ENCRYPTION_KEY`, `POSTGRES_PASSWORD`, `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`, `POSTGRES_BIND=127.0.0.1`) and add `ATR_VERSION=1.0`. Pin a released version rather than relying on `latest`.
4. Start it:

   ```powershell
   docker compose -f docker-compose.desktop-postgres.yml up -d
   ```

5. Open `https://localhost:8443`, accept the one-time certificate warning and sign in with the seed account. The WebApp is not published on 8080 in this file, because login only works over HTTPS (see step 3 above). The same text, for the Docker Hub overview page, is in `docker/DockerHub-README.md`.

Backups are written to `backups/` next to the compose file. To update, set `ATR_VERSION` to the new version, then run `docker compose -f docker-compose.desktop-postgres.yml pull` and the `up -d` command again. As with the other flavors there is no schema upgrade path between versions (ADR-0009), so treat the data as disposable.

### Publishing the images (maintainers)

Log in once with `docker login -u adrkrz` (a Docker Hub access token with Read & Write permission), then from any folder:

```powershell
./docker/publish-images.ps1 -Version 1.0
```

It builds the four Dockerfiles with the repository root as context and pushes `<component>-<Version>` and `<component>-latest`. Use `-NoPush` to build only, or `-MultiArch` to publish `linux/amd64` and `linux/arm64` (needed for Apple-silicon machines). The images contain no secrets: every credential comes from the `.env` file at run time. The full procedure (Docker Hub setup, versioning, verification, troubleshooting) is in [Build Docker Hub images from source code](Build%20Docker%20Hub%20images%20from%20source%20code.md).

## SQLite flavor

```bash
docker compose --project-directory . -f docker/docker-compose.sqlite.yml up --build -d
```

It uses the placeholder seed account from the compose file (`admin@example.com`) and has the same Secure-cookie limitation over plain HTTP. The proxy override uses the same `webapp` service name and should work with it too (add `-f docker/docker-compose.local-proxy.yml`), but this combination has not been tested.

## Everyday commands

Same `-f` files as the start command (shortened here to `<files>`):

```bash
docker compose --project-directory . <files> ps
docker compose --project-directory . <files> logs -f worker
docker compose --project-directory . <files> restart webapp
docker compose --project-directory . <files> down        # stop, keep data
docker compose --project-directory . <files> down -v     # also delete the database volume: ALL DATA IS LOST
```

To update: `git pull`, then the same `up --build -d`. If the new version changes the schema, start from an empty database (`down -v`, then `up`).

## Backups

The PostgreSQL flavor writes a gzipped `pg_dump` to `backups/daily/` every night at 03:00 and keeps 14 days (a machine asleep at 03:00 skips that night). Take one now with `... exec backup /backup.sh`. Restore into an empty database from inside the containers (works on Windows too):

```bash
docker compose --project-directory . <files> exec -T backup sh -c 'zcat /backups/daily/<file>.sql.gz | PGPASSWORD=$POSTGRES_PASSWORD psql -q -h postgres -U gxpaudittrail -d gxpaudittrail > /dev/null'
```

In Git Bash on Windows, paths starting with `/` are rewritten; prefix such commands with `MSYS_NO_PATHCONV=1` or use PowerShell.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| Login or any form returns 500, log mentions `SecurePolicy = Always` | Plain HTTP. Use `https://localhost:8443` and start with both `-f` files |
| `password authentication failed` | An older database volume with a different password. If its data is not needed: `down -v` and start again |
| API or MCP returns `401` with a correct key | Key from the other tab, or `ENCRYPTION_KEY` empty or changed after the key was generated |
| Uploads stay `Queued` | Check the worker log; a large file ahead of them is likelier than a fault (one job at a time). On SQLite there is no worker |
| Port in use | Stop the other program or change the left side of the `ports` mapping |
| Container killed or very slow on a big file | Not enough memory for Docker; raise it |
