# Running GxPAuditTrailReview on a VPS with Docker: from first demo to a hardened production setup

A single Linux server and Docker Compose can run the whole platform: web app, API, background worker, MCP server, database and nightly backups. That makes it the cheapest way to get a working environment, and with some care it can be more than a demo. This article shows how to deploy it, by hand and with a one-click pipeline, and then what to add so the server is fit to hold real data.

It also says plainly what Docker cannot fix, because for a GxP tool that matters as much as the setup itself.

## Read this first: what "production" means here

The Docker deployment runs on **PostgreSQL** and builds its schema from the EF Core model at startup. The reference deployment runs on **SQL Server** with hand-written, numbered SQL scripts. Two consequences:

1. **Computer system validation is the customer's responsibility.** Under your own quality system, you validate the system in your environment. What we offer is the Validation Package, a set of **templates** you can adapt and execute yourself, and what we run ourselves is our automated tests at release. The templates are written around the SQL Server install, so on Docker and PostgreSQL you will need to adapt the IQ/OQ steps and test evidence to this stack (containers, PostgreSQL, the reverse proxy, backups), and have QA approve that approach. The Azure deployment uses the SQL Server schema, so it stays closer to the templates as written.
2. **Upgrades have a technical limit.** The schema is created once, at first start. There are no migration scripts for PostgreSQL, so a release that changes the schema **cannot be applied to an existing database** by this deployment. Until that exists, every upgrade means: take a backup, check whether the release changes the schema, and be prepared to start from an empty database for a release that has them. For long-lived records this is a real constraint, whatever your validation approach.

If you can live with both (and, for a regulated use, your QA has accepted the adapted validation), the rest of this article is how to run it properly.

## What you get

`docker/docker-compose.postgres.yml` starts six containers:

| Service | Port | Purpose |
|---|---|---|
| `postgres` | 5432 | PostgreSQL 16 on a Docker volume |
| `webapp` | 8080 | The UI, where reviewers work |
| `api` | 8081 | Integration Hub API, API-key protected |
| `worker` | none | Processes queued uploads, optional FTP polling |
| `mcp` | 8082 | Read-only MCP server for QA data exploration |
| `backup` | none | Nightly `pg_dump` at 03:00, 14 days kept |

The application services use `restart: unless-stopped` and wait for the database health check before starting. A Worker must run wherever the API runs, because every API upload is a queued job. The compose file includes one.

There is also a SQLite flavor (WebApp only, no Worker). Do not use it for anything beyond a quick look.

## Sizing the server

Audit trail files are parsed in memory, so RAM decides what you can process. A small VPS is fine for typical files, but a multi-million-row export needs a lot of memory, and a large file blocks every job behind it because the Worker processes strictly one job at a time. Size for your largest expected file, plus headroom for PostgreSQL.

## Deploying by hand

**1. Get the code**

```bash
mkdir -p /var/AuditTrailReview && cd /var/AuditTrailReview
git clone <repository-url> .
```

For production, deploy a **tagged release**, not whatever is on `master`: `git checkout <release-tag>`. For a private Azure DevOps repository, use a personal access token with *Code: Read* scope.

**2. Create the `.env` with real secrets**

```bash
umask 077
{
  echo "ENCRYPTION_KEY=$(openssl rand -base64 32)"
  echo "POSTGRES_PASSWORD=$(openssl rand -base64 48 | tr -d '/+=\n' | cut -c1-24)"
  echo "SEED_ADMIN_EMAIL=<admin e-mail>"
  echo "SEED_ADMIN_PASSWORD=$(openssl rand -base64 48 | tr -d '/+=\n' | cut -c1-24)aA1!"
  echo "POSTGRES_BIND=127.0.0.1"
  echo "TRUSTED_PROXY_NETWORK=172.16.0.0/12"
} > .env
```

Why each line matters:

- **`ENCRYPTION_KEY`** encrypts stored settings (the AI key, the SMTP password) and the generated API and MCP keys. The WebApp, API, Worker and MCP server must share the **same** value; Compose feeds all four from this one entry. If it is empty, saving those settings fails with a `500` and every API and MCP request returns `401`. If it is lost, encrypted data cannot be recovered. **Store a copy in a password manager or vault, outside the server.**
- **`POSTGRES_PASSWORD`** is only read when PostgreSQL first initialises its volume. Changing it later does not change the database.
- **The admin password** needs a special character, hence the trailing `!`. It is seeded once against an empty user table. Change it at first login.
- **`POSTGRES_BIND=127.0.0.1`** stops PostgreSQL being published to the internet.

The `.env` is gitignored. Never commit it.

**3. Build and start**

```bash
docker compose --project-directory . -f docker/docker-compose.postgres.yml up --build -d
docker ps
```

Always run Compose from the repository root with `--project-directory .`, so the build context, `.env` and `./backups` resolve correctly.

**4. Generate API keys**

There is deliberately no default key. Sign in as the admin and open *Admin Panel > Settings > API* (Integration Hub API) or *Settings > MCP*. Copy the raw key immediately, because it is shown once. The two key pools are separate. Issue one key per caller, and revoke it from the same screen when it is no longer needed.

## Deploying with the pipeline

`pipelines/pipeline-deploy-on-mikrus-vps.yml` automates the steps above from SSH access alone. It was written for a Mikrus VPS, but the script is plain Docker over SSH.

**One-time setup:** create a pipeline from the YAML and add a **secret** variable `VPS_SSH_PASSWORD` (a secret variable rather than a run parameter, because parameters are visible in the run details).

**Each run:** give it the host, SSH port, user and the admin e-mail. It validates the input, packages the checkout (without `.git`, build output, backups or any `.env`), uploads it, and runs `deploy/mikrus/remote-deploy.sh` on the server. That script:

- installs Docker if it is missing,
- on the first run only, generates `.env` with the secrets above (mode 600, never printed in the log),
- builds and starts the stack,
- waits up to three minutes for the WebApp, API and MCP server to respond, and prints container status and logs if one does not.

Read the generated admin password with:

```bash
ssh -p <ssh-port> <user>@<vps-host> grep SEED_ADMIN_PASSWORD /var/AuditTrailReview/.env
```

Re-running redeploys the code and keeps the data and `.env`. Tick `resetDatabase` only to wipe the database. The script also refuses to generate new secrets over an existing database volume, because the old data is tied to the old password and key, and tells you so instead of failing with "password authentication failed".

Two limits of the pipeline, for production: it deploys whatever the pipeline's branch contains (run it from a release tag or a protected branch), and it authenticates with an SSH **password**. Prefer key-based SSH, and see the hardening list below.

## Hardening checklist for production

This is what turns the demo setup into something you can leave running.

**Network and access**

- Put a reverse proxy in front for HTTPS and a real domain. Caddy, nginx or Traefik all work. Only ports 80 and 443 should reach the internet.
- Firewall everything else: keep 8080, 8081, 8082 and 5432 closed to the internet, and publish them only on `127.0.0.1` if the proxy runs on the host. The compose file publishes 8080 to 8082 on all interfaces by default, so restrict them in the firewall or by changing the `ports` mappings to `127.0.0.1:8080:8080` and so on.
- Use SSH keys, disable password login and root login over SSH, and keep the OS patched.
- Consider putting the API and MCP endpoints behind an IP allow-list at the proxy, since they are only called by known systems.

**Proxy trust (the one that bites)**

The WebApp's cookies are `Secure`-only, so the proxy must send `X-Forwarded-Proto: https`, and its address must be listed in `ForwardedHeaders__KnownNetworks__0` or `KnownProxies` (the generated `.env` sets `TRUSTED_PROXY_NETWORK` for a proxy on the Docker host). If login fails with a `500` mentioning `AntiforgeryOptions.Cookie.SecurePolicy = Always`, one of the two is wrong. If the login log shows the proxy's address for every user, the trusted list is missing the proxy, and you lose the real client IP in your audit trail. Only list addresses you control, never `0.0.0.0/0`.

**Backups you can actually restore**

The `backup` service writes gzipped dumps to `./backups/daily/` every night and keeps 14 days. That alone is not a backup strategy, because those files live on the same disk as the database.

- **Copy them off the server** every day (`scp` or `rsync` to another host or object storage).
- **Test a restore** into an empty database on a scratch machine, and record that you did. An untested backup is a hope.
- Restore into an **empty** database, otherwise the dump's `CREATE` and `INSERT` statements collide with existing data:

```bash
gunzip -c backups/daily/<file>.sql.gz | docker compose --project-directory . -f docker/docker-compose.postgres.yml exec -T postgres psql -U gxpaudittrail -d gxpaudittrail
```

- Back up the `.env` (or at least the encryption key) separately and securely. A database dump without the key is only partly usable.
- Take a manual dump before every upgrade: `docker compose ... exec backup /backup.sh`.

**Operations**

- Check `docker ps` and the logs on a schedule, or add an external uptime check against the WebApp URL and the MCP `/health` endpoint.
- Watch disk space: the database volume, the backups and Docker images all grow. Do not run `docker system prune -a --volumes` on this host, because it removes the data volumes of stopped containers.
- Use `logs -f worker` first when uploads stay `Queued`: a big file ahead of them is waiting, not stuck.
- Plan for a **single WebApp instance**. Data Protection keys are not shared or persisted, so scaling out would break login cookies, and recreating the container logs everyone out.
- Keep a short runbook: where the server is, who has access, where the key copy lives, how to restore.

## Upgrading

Until PostgreSQL migrations exist, treat each release like this:

1. Check whether the new release changes the schema.
2. Take a manual backup and copy it off the server.
3. If the schema did **not** change: check out the new tag and run `up --build -d`.
4. If it **did**: the existing database cannot be upgraded in place. Plan a maintenance window, and decide whether you can start empty.

This is the single biggest reason to prefer the SQL Server paths for long-lived, regulated data.

## Which deployment for which purpose?

| Situation | Use |
|---|---|
| Try the UI on a laptop | Docker Compose locally |
| Demo, pilot, internal use, or a regulated use where you adapt your validation to this stack | **Docker on a hardened VPS** (this article) |
| Customer environment with managed SQL, Key Vault secrets and no shared passwords | Azure Container Apps |
| Regulated records, validated with the least adaptation of the validation templates | The manual SQL Server install |

The manual install also runs on a Linux or Windows VPS, so if you want your own server **and** the validation templates as written, that is the combination to choose.
