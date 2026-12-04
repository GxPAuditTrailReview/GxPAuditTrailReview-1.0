# Try GxPAuditTrailReview on your own machine: a step-by-step Docker Desktop install

The quickest way to see GxPAuditTrailReview working is to run it on your own laptop. No SQL Server, no cloud subscription, no server to request, and no source code to download or build: Docker Desktop, one compose file, and about ten minutes. The application is published as ready-made images on Docker Hub. This guide takes you from nothing to a signed-in system with a working API, and covers the few places where the install is not as obvious as it looks.

## What this is, and what it is not

This is a **local evaluation setup**. It is a good way to:

- see the review workflow, the 19 rules and the findings on your own audit trail exports,
- try the API, the background worker and the MCP server,
- let a colleague or QA reviewer click around before anything is decided.

It is **not** a place for records you need to keep. It runs on PostgreSQL and builds its database from the application model at first start, and there is no upgrade path between versions, so treat the data as disposable. Validating a system for GxP use is your own responsibility under your quality system, and a laptop is not the place to do it.

## What you get

The compose file starts the whole product from the public Docker Hub repository [`adrkrz/gxpaudittrailreview`](https://hub.docker.com/r/adrkrz/gxpaudittrailreview). The four application images are tagged by component and version (`webapp-1.0`, `api-1.0`, `mcp-1.0`, `worker-1.0`):

| Container | Port | What it does |
|---|---|---|
| `postgres` | 5432 (this machine only) | The database, on a Docker volume |
| `webapp` | none (reached through `caddy`) | The web application |
| `caddy` | **8443** | Local HTTPS in front of the web app (see step 4) |
| `api` | 8081 | The API for scripted uploads |
| `worker` | none | Processes queued uploads |
| `mcp` | 8082 | Read-only MCP server for QA data exploration |
| `backup` | none | Nightly database dump |

The web application is deliberately **not** published on its own port. You reach it only through `https://localhost:8443`, for the reason explained in step 4.

## Before you start

You need:

- **Docker Desktop** (Windows with WSL2, or macOS), running.
- **About 8 GB of free RAM for Docker**, more if you want to try large files. Audit trail files are parsed in memory, so the size of the biggest file you can process is limited by it. On Windows with WSL2, raise the limit in `%UserProfile%\.wslconfig` (for example `memory=8GB`) and run `wsl --shutdown` before restarting Docker Desktop.
- **Free ports:** 8443, 8081, 8082 and 5432.

You do not need Git or the source code. The commands below are PowerShell, which is what most Windows users have. They work the same on macOS or Linux, except for creating the `.env` file, where a bash alternative is shown.

## Step 1: make a folder and get the compose file

Create an empty folder for your installation and put the compose file in it. Everything lives in this one folder: the compose file, your `.env` and, later, the `backups` folder.

```powershell
mkdir C:\atr
cd C:\atr
```

Download `docker-compose.desktop-postgres.yml` from the project's `docker` folder into `C:\atr`. All commands from here on run **from this folder**.

## Step 2: create your `.env` file

The `.env` file holds the secrets for your installation. It is read automatically by Docker Compose from the folder you run it in. **Never share it or commit it anywhere.** The file must be named exactly `.env`, next to the compose file (Notepad likes to add `.txt`; the commands below avoid that).

```powershell
$b = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
"ENCRYPTION_KEY=$([Convert]::ToBase64String($b))" | Out-File -Encoding ascii .env
Add-Content -Encoding ascii .env "POSTGRES_PASSWORD=<letters and digits only>"
Add-Content -Encoding ascii .env "SEED_ADMIN_EMAIL=<your e-mail>"
Add-Content -Encoding ascii .env "SEED_ADMIN_PASSWORD=<a strong password>"
Add-Content -Encoding ascii .env "POSTGRES_BIND=127.0.0.1"
Add-Content -Encoding ascii .env "ATR_VERSION=1.0"
```

On macOS or Linux, the first line is simply `printf 'ENCRYPTION_KEY=%s\n' "$(openssl rand -base64 32)" > .env`, and the others can be appended with `echo ... >> .env`.

What each line is for:

- **`ENCRYPTION_KEY`** encrypts the settings the application stores (an AI key, an SMTP password) and the API and MCP keys you will generate. All four server containers share it, and Compose feeds them from this one value. If it is empty, saving those settings fails and every API and MCP request is rejected with `401`. **Keep a copy outside this folder.** If it is lost, anything encrypted with it cannot be recovered.
- **`POSTGRES_PASSWORD`**: letters and digits only, because it is embedded in a connection string. PostgreSQL reads it only the first time it creates its volume, so changing it later does not change the database (see *When something goes wrong*).
- **`SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD`** create your first administrator, once, when the user table is empty. The password needs a mix of upper case, lower case, digits and a special character. Change it after your first login.
- **`POSTGRES_BIND=127.0.0.1`** makes the database reachable only from your machine, not from your network.
- **`ATR_VERSION`** selects which published version of the four images to run. Pin a released version such as `1.0`. If you leave it out, the compose file uses the moving `latest` tag, which can change under you.

If you skip the `.env`, the stack still starts, but with placeholder passwords and no encryption key. Do not do that on a machine that is on a network.

## Step 3: start it

```powershell
docker compose -f docker-compose.desktop-postgres.yml up -d
```

The first run downloads the four application images (about 500 MB in total) plus PostgreSQL, Caddy and the backup image, so allow a few minutes. There is nothing to build. Check that everything is up:

```powershell
docker compose -f docker-compose.desktop-postgres.yml ps
```

You should see the seven containers listed above, with PostgreSQL showing `(healthy)`. In Docker Desktop they appear together as one `gxpaudittrail` group.

Do not start the images one by one from Docker Desktop's *Run* button. They are parts of one system: they need PostgreSQL, a shared encryption key and the right startup order, and the compose file supplies all of that.

## Step 4: why you open HTTPS on port 8443

The web application marks its login and security cookies as **Secure-only**, a deliberate hardening choice. Over plain HTTP the application sees a non-HTTPS request and refuses to render any page with a form: the login page returns **HTTP 500** with the message "the current request is not an SSL request". We confirmed this on a clean Docker Desktop install.

So the compose file includes a small Caddy proxy that serves the app on **`https://localhost:8443`** with a certificate it generates locally, and tells the application the original request was HTTPS. The application trusts that information only from the Docker network the proxy runs on, which is the same mechanism you would use with a real reverse proxy on a server. Because the web application itself is not published on any other port, there is no wrong address to open by mistake.

This address works on the machine that runs Docker. It is not meant for other computers: the certificate is valid only for `localhost`.

## Step 5: sign in

Open **https://localhost:8443**.

Your browser will warn that the certificate is not trusted, because it was issued by Caddy's own local authority. On your own machine you can proceed past the warning. If you would rather trust it permanently, copy the certificate out and add it to your trusted roots:

```powershell
docker compose -f docker-compose.desktop-postgres.yml cp caddy:/data/caddy/pki/authorities/local/root.crt .\caddy-root.crt
```

Sign in with the e-mail and password from your `.env`. You should land on the dashboard. Change the password straight away.

## Step 6: generate keys for the API and MCP server

There are no default API keys, on purpose. As an administrator, open **Admin Panel > Settings**:

- the **API** tab creates keys for the Integration Hub API (port 8081),
- the **MCP** tab creates keys for the MCP server (port 8082).

The raw key is shown **once**, so copy it immediately. The two key pools are separate: a key from one tab does not work on the other. You can confirm the services are protected before you have a key:

```powershell
curl.exe -s -o NUL -w "%{http_code}`n" -X POST http://localhost:8081/api/ScanProcessing/scan     # 401 without a key
curl.exe -s -o NUL -w "%{http_code}`n" http://localhost:8082/health                              # 200
```

Remember that the API never processes a file itself: every upload becomes a queued job that the worker picks up, and callers poll for the result.

## Step 7: try it with a real file

Upload a small audit trail export from one of your own systems (a CSV export is the simplest) from the web application's upload page, and open the resulting scan to see which rules produced findings. Start small. A big file holds up every job behind it, because the worker processes one job at a time.

## Everyday commands

Every command is run from your installation folder (`C:\atr`) with the same compose file. To keep them short, define a helper for the session:

```powershell
function atr { docker compose -f docker-compose.desktop-postgres.yml @args }

atr ps                     # what is running
atr logs -f worker         # follow one service's log
atr restart webapp
atr down                   # stop and remove containers, keep your data
atr down -v                # also delete the database: ALL DATA IS LOST
```

### Updating to a newer version

Set `ATR_VERSION` in `.env` to the new version, then:

```powershell
atr pull
atr up -d
```

Check the release notes first: there is no upgrade path, so if the new version changes the database schema you start from an empty database (`atr down -v`, then `atr up -d`).

## Backups

The `backup` service writes a compressed dump of the database to the `backups\daily` folder next to your compose file every night at 03:00 and keeps 14 days. If your laptop is asleep at 03:00, that night is skipped. Take one on demand:

```powershell
atr exec backup /backup.sh
Get-ChildItem backups\daily
```

To restore, the simplest route on Windows runs entirely inside the containers (replace the file name with yours). Restore into an **empty** database, for example after `atr down -v` and a fresh `atr up -d`, otherwise the dump collides with existing data:

```powershell
atr exec -T backup sh -c 'zcat /backups/daily/<file>.sql.gz | PGPASSWORD=$POSTGRES_PASSWORD psql -q -h postgres -U gxpaudittrail -d gxpaudittrail > /dev/null'
```

(The `> /dev/null` hides a long list of harmless `setval` lines; real errors still show.)

We restored a dump this way into a scratch database and found all 19 rules back in place. The dumps sit on your own disk, so copy anything you care about somewhere else.

## When something goes wrong

- **Login returns a 500 and the log mentions `SecurePolicy = Always`.** You reached the app over plain HTTP. Use `https://localhost:8443`.
- **The browser says the connection is not private.** Expected, see step 5.
- **`password authentication failed for user "gxpaudittrail"` in a service's log.** PostgreSQL reads `POSTGRES_PASSWORD` only when it first creates its volume. A volume from an earlier install, or from before you changed the password, is still there with the old one. If the data does not matter, run `atr down -v` and start again. Note that `down -v` deletes the database volume of **every** stack that uses the project name `gxpaudittrail`, including a developer stack built from source on the same machine.
- **`Cannot load library libgssapi_krb5.so.2` in a log.** Harmless: Kerberos is not used.
- **The values in `.env` seem to be ignored.** The file must be called exactly `.env` (not `.env.txt`) and sit in the same folder you run the command from.
- **API or MCP calls return `401` with a correct key.** Either the key came from the other tab, or `ENCRYPTION_KEY` is empty or was changed after the key was generated.
- **A port is already in use.** Something else is on 8443, 8081, 8082 or 5432. Stop it, or change the left-hand side of the `ports` mapping in the compose file.
- **Uploads stay `Queued`.** Look at `atr logs -f worker`. A large file ahead of them is more likely than a fault, since jobs run one at a time.
- **A container is killed or very slow on a big file.** Docker does not have enough memory. Raise it in Docker Desktop settings, or `.wslconfig` on WSL2.
- **`exec ... /backup.sh` fails with a path like `C:/Program Files/Git/backup.sh` in Git Bash.** Git Bash rewrites paths that start with `/`. Run it from PowerShell, or prefix the command with `MSYS_NO_PATHCONV=1`.

## Clean up

When you are done:

```powershell
atr down -v
```

This removes the containers and **the database**. Delete the installation folder (including its `backups` folder) if you no longer need it. To free disk space you can also remove the downloaded images in Docker Desktop (Images, filter on `adrkrz/gxpaudittrailreview`).

## Where to go next

If this convinced you, the next step is not to grow this setup. For a shared test environment, a small server running the same containers with a real domain and certificate is the natural step. For regulated use, an installation on SQL Server (on your own server or in Azure) is the route that stays closest to the validation templates, and validating it is your responsibility under your quality system.
