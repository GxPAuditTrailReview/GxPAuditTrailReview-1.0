# GxP Audit Trail Review

Rule-based review of audit trails (19 rules, optional AI analysis) for GxP-regulated systems. This repository holds the prebuilt images so you can run the full stack on a desktop with Docker, with no source code and no build.

> **Evaluation and functional testing only.** This Docker/PostgreSQL flavor is not the supported production deployment (which uses SQL Server). There is no upgrade path between versions: treat the data as disposable.

## Images

Repository: https://hub.docker.com/r/adrkrz/gxpaudittrailreview. One repository, the component is in the tag:

| Tag | What it is |
|---|---|
| `webapp-<version>` | Web application (Razor Pages, Identity) |
| `api-<version>` | Integration Hub API (API-key HTTP API) |
| `mcp-<version>` | Read-only MCP server for data exploration |
| `worker-<version>` | Background Worker Service (large uploads, API uploads, FTP) |

Each component also has a moving `-latest` tag. Pin a version (for example `1.0`) rather than using `latest`.

## Quick start

You need Docker Desktop (Windows with WSL2, or macOS) and free ports 8443, 8081, 8082 and 5432.

1. Create an empty folder and download `docker-compose.desktop-postgres.yml` from the project's `docker/` folder into it.
2. In the same folder create a file named `.env`:

   ```
   ENCRYPTION_KEY=<base64 of 32 random bytes>
   POSTGRES_PASSWORD=<letters and digits only>
   SEED_ADMIN_EMAIL=you@example.com
   SEED_ADMIN_PASSWORD=<upper + lower case, a digit and a special character>
   POSTGRES_BIND=127.0.0.1
   ATR_VERSION=1.0
   ```

   Generate the key in PowerShell:

   ```powershell
   $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
   ```

   or in bash: `openssl rand -base64 32`. Keep a copy of the key: a lost key cannot be recovered.

3. Start the stack:

   ```
   docker compose -f docker-compose.desktop-postgres.yml up -d
   ```

4. Open **https://localhost:8443** and accept the one-time certificate warning (the certificate is generated locally for `localhost`). Sign in with the seed account from your `.env` and change the password.

Use `https://localhost:8443` only. The web application is not published on any other port, because its login cookies work over HTTPS only. This address works on the machine running Docker, not from other computers.

## What starts

PostgreSQL 16, the web app, a Caddy HTTPS proxy (8443), the Integration Hub API (8081), the MCP server (8082), the Worker Service, and a nightly `pg_dump` backup into `./backups` (kept 14 days; copy it off the machine).

API and MCP keys are generated in the web app: Admin Panel > Settings > API / MCP. The raw key is shown once.

## Everyday commands

```
docker compose -f docker-compose.desktop-postgres.yml ps
docker compose -f docker-compose.desktop-postgres.yml logs -f worker
docker compose -f docker-compose.desktop-postgres.yml down          # stop, keep data
docker compose -f docker-compose.desktop-postgres.yml down -v       # stop and delete all data
```

To update, set `ATR_VERSION` to the new version, then run `pull` and `up -d`.

## Troubleshooting

- **`password authentication failed for user "gxpaudittrail"`**: PostgreSQL reads `POSTGRES_PASSWORD` only when it first creates its volume. After changing the password, run `down -v` (this deletes the data) and start again.
- **Login page returns HTTP 500**: you opened a plain-HTTP address. Use `https://localhost:8443`.
- **`libgssapi_krb5.so.2` message in a log**: harmless, Kerberos is not used.
- **Large uploads stay Queued**: the `worker` container must be running.

## Not included

No secrets are baked into the images; every credential comes from your `.env`. The images are built for `linux/amd64` unless the tag notes otherwise.
