# Integration Hub API for developers: upload an audit trail, poll the result and handle errors

This is the hands-on companion to *Connecting your software to GxPAuditTrailReview*. It describes the two calls of the **Integration Hub API**, shows working examples in curl, PowerShell, Python and C#, and lists what can go wrong and what to do about it. It is written for whoever builds the sender: a script next to a LIMS, a post-export hook in an MES, a workflow in n8n, an in-house tool.

## The contract in one table

| | Upload | Status |
|---|---|---|
| **Request** | `POST /api/ScanProcessing/scan?systemId=<id>` | `GET /api/ScanProcessing/scan/<jobId>` |
| **Auth** | `X-Api-Key: <key>` header | same |
| **Body** | `multipart/form-data`, one file in the field named **`file`** | none |
| **Success** | `202 Accepted` | `200 OK` |
| **Returns** | `jobId`, `status`, `statusUrl` | `jobId`, `status`, `scanId`, `fileName`, `systemId`, `errorMessage` |

Base URL: wherever the Integration Hub API is hosted (port 8081 in the standard Docker Compose setup, normally behind an HTTPS reverse proxy in production). Use HTTPS; the API redirects plain HTTP and sends HSTS outside development.

## Before the first call

1. **Create the system** in the web application, and note its numeric ID (it is in the address of the system's pages). The `systemId` query parameter must be an existing system. `0`, or omitting it, stores the scan as unassigned.
2. **Generate a key** in *Admin Panel, Settings, API*. It is shown once. Store it in your secret store, not in the script. This is a different pool from the MCP keys.
3. **Check the file** with the *Preview* function in the web application so you know the columns are recognised.
4. **Confirm a Worker Service is running** next to the API. Without one, every upload is accepted and none is processed.

## Upload a file

The file type is decided by the **file name extension**: `.csv`, `.xml` or `.json`. The `Content-Type` of the file part is not used, so a CSV sent as `text/csv` or as `application/octet-stream` behaves the same. CSV files with comma or semicolon delimiters are detected automatically.

### curl

```bash
curl -sS -X POST "https://atr-api.example.com/api/ScanProcessing/scan?systemId=3" \
  -H "X-Api-Key: $ATR_API_KEY" \
  -F "file=@lims-audit-trail-2026-11.csv"
```

A successful response is `202 Accepted`:

```json
{
  "jobId": 481,
  "status": "Queued",
  "statusUrl": "/api/ScanProcessing/scan/481"
}
```

`statusUrl` is a path relative to the API host. Keep the `jobId`: it is your receipt.

### PowerShell 7

```powershell
$base = 'https://atr-api.example.com'
$headers = @{ 'X-Api-Key' = $env:ATR_API_KEY }

$job = Invoke-RestMethod -Method Post `
    -Uri "$base/api/ScanProcessing/scan?systemId=3" `
    -Headers $headers `
    -Form @{ file = Get-Item 'D:\Exports\lims-audit-trail-2026-11.csv' }

$job.jobId
```

`-Form` needs PowerShell 7 or later. On Windows PowerShell 5.1, call `curl.exe` as above instead.

### Python

```python
import os, requests

BASE = "https://atr-api.example.com"
HEADERS = {"X-Api-Key": os.environ["ATR_API_KEY"]}

def upload(path: str, system_id: int) -> int:
    with open(path, "rb") as f:
        r = requests.post(
            f"{BASE}/api/ScanProcessing/scan",
            params={"systemId": system_id},
            headers=HEADERS,
            files={"file": (os.path.basename(path), f)},
            timeout=(10, 1200),   # connect, read: leave headroom for large files
        )
    r.raise_for_status()
    return r.json()["jobId"]
```

### C#

```csharp
using System.Net.Http.Headers;
using System.Text.Json;

using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
client.DefaultRequestHeaders.Add("X-Api-Key", Environment.GetEnvironmentVariable("ATR_API_KEY"));

await using var stream = File.OpenRead(path);
using var form = new MultipartFormDataContent();
form.Add(new StreamContent(stream), "file", Path.GetFileName(path));

var response = await client.PostAsync(
    $"{baseUrl}/api/ScanProcessing/scan?systemId={systemId}", form);
var body = await response.Content.ReadAsStringAsync();
response.EnsureSuccessStatusCode();

var jobId = JsonDocument.Parse(body).RootElement.GetProperty("jobId").GetInt32();
```

The form field **must be called `file`**. A different name gives a `400 File is required`.

## Check the result

The upload only tells you the file is safely queued. To learn the outcome, poll the status endpoint.

```bash
curl -sS -H "X-Api-Key: $ATR_API_KEY" \
  "https://atr-api.example.com/api/ScanProcessing/scan/481"
```

```json
{
  "jobId": 481,
  "status": "Completed",
  "scanId": 212,
  "fileName": "lims-audit-trail-2026-11.csv",
  "systemId": 3,
  "errorMessage": null
}
```

The `status` values:

| Status | Meaning | What the sender does |
|---|---|---|
| `Queued` | Stored, waiting for the Worker Service | Keep polling |
| `Processing` | The Worker is reading and reviewing it | Keep polling |
| `Completed` | The scan exists; `scanId` identifies it | Record the `scanId` and stop |
| `Failed` | Could not be processed; `errorMessage` says why | Alert a person, fix the cause, resubmit |

`scanId` is the identifier of the finished scan in the web application, and the same ID the MCP tools use (`get_scan_summary`, `get_scan_findings`). An unknown `jobId` returns `404`.

### A polling loop that behaves

The Worker polls for new jobs on an interval (30 seconds by default) and handles jobs **one at a time**. A large file ahead of yours can therefore add minutes. So:

- Start with a delay of several seconds, not milliseconds. The bundled Console client polls every 5 seconds.
- Back off for long waits, and set an overall limit. The Console client gives up waiting after 60 minutes, and the job carries on regardless: stopping to wait never cancels it.
- Stay well inside the rate limit (below). One status call every few seconds per job is fine; a tight loop is not.

```python
import time

def wait_for_scan(job_id: int, poll_seconds: int = 5, max_minutes: int = 60) -> dict:
    deadline = time.monotonic() + max_minutes * 60
    while time.monotonic() < deadline:
        r = requests.get(f"{BASE}/api/ScanProcessing/scan/{job_id}",
                         headers=HEADERS, timeout=30)
        r.raise_for_status()
        job = r.json()
        if job["status"] in ("Completed", "Failed"):
            return job
        time.sleep(poll_seconds)
    raise TimeoutError(f"Job {job_id} still running after {max_minutes} minutes")

job_id = upload("lims-audit-trail-2026-11.csv", system_id=3)
result = wait_for_scan(job_id)
if result["status"] == "Failed":
    raise RuntimeError(result["errorMessage"])
print("Scan", result["scanId"])
```

A scheduled sender does not have to wait at all. It can store the `jobId`, finish, and check the status in a second, later step.

## Responses and errors

| Code | When | What to do |
|---|---|---|
| `202` | File accepted and queued | Keep the `jobId` |
| `400` | `File is required.` (missing, empty, or wrong form field name) | Send a non-empty file in the field `file` |
| `400` | File name longer than 450 characters | Shorten the name |
| `400` | `Unsupported file type '.xlsx' ... Supported types are .csv, .xml, .json.` | Export as CSV, XML or JSON, with the right extension |
| `400` | File larger than the supported maximum (about 736 MB) | Split the export, or use FTP for very large files |
| `400` | `System with ID n not found.` | Create the system, or correct `systemId` |
| `401` | Key missing, empty, unknown or revoked | Check the header and the key; ask an administrator |
| `404` | Unknown `jobId` on the status call | Check the ID |
| `413` | Request body over the server's hard limit (786,432,000 bytes) | As for the size rule above |
| `429` | Rate limit exceeded | Wait for the number of seconds in `Retry-After`, then retry |
| `503` | Database unavailable | Retry later; alert if it persists |

The `400` messages are human-readable text rather than a structured error object, so log the response body as it is.

**Rate limit.** The default is 60 requests per 60-second window, counted separately for each key (an administrator can change the configuration). A request without a valid key is counted against the caller's IP address instead. When you hit the limit the body is `{"error": "Too many requests. ..."}` and the `Retry-After` header gives the delay in seconds. Honour it; do not retry in a loop.

**Retries.** The status and upload calls differ in how safely they can be retried:

- Retrying a **status** call is always safe.
- Retrying an **upload** is not idempotent. The endpoint does not look for duplicates, so an upload whose response you never received (a timeout after the file was sent) may already be queued. Before resending after an ambiguous failure, decide how you will avoid a double scan: keep a local record of delivered files and their `jobId`s, and only resend after a clear `4xx`/`5xx` rejection.
- A job that reaches `Failed` after the Worker's own retries will not run again by itself. Fix the cause and submit it again as a new upload.

## Designing a sender you can trust in a GxP setting

- **One file, one system, one scope.** Send one export per system per run, and name files so the scope is obvious (system, period). The file name is stored with the job and shown in the application.
- **Keep a delivery log on the sender side.** For every file: name, a hash of its content, the time sent, the `jobId`, the final status and the `scanId`. It is the evidence that what was exported is what was reviewed, and it is what prevents duplicates.
- **Do not alter the export.** Send what the source system produced. Transformations between the system and the review undermine the data integrity the review is meant to protect. If a system's columns have unusual names, teach the application the vocabulary (Engine Settings, *Upload Header Mapping*) instead of rewriting the file.
- **Fail loudly.** A sender that swallows errors creates exactly the silent gap an inspector asks about. Alert on `Failed`, on any non-`2xx` upload, and on "no delivery for a system in longer than its review period".
- **Protect the key.** Secret store or environment variable, never source control or the file itself. One key per sender, revoked when the sender is retired or the key is suspected leaked.
- **Use HTTPS and a valid certificate.** Do not disable certificate validation in the sender to get past a development certificate; fix the certificate.
- **Do not run uploads in parallel to "go faster".** The Worker processes one job at a time, so parallel uploads only fill the queue and put more load on the API. Send sequentially.
- **Treat a change to the export as a change.** A new column order, a renamed header, a different delimiter or date format changes what the review sees. Preview the new format first.

## The no-code route: the Console client

If you do not want to write a sender, `AuditTrailReview.Console` is a ready-made client. Put the API address and key in the `appsettings.json` next to the executable:

```json
{
  "ScanApi": {
    "BaseUrl": "https://atr-api.example.com",
    "ApiKey": "<your key>"
  }
}
```

Start it and enter `scan <path to file>`. It uploads the file, polls the job every 5 seconds and prints `Scan completed. Scan id: <n>` or the failure reason, and it logs to a local rolling file. Two limits to know: it sends `systemId=0` (the scan is stored unassigned), and it is interactive, so it suits manual or trial use better than unattended automation. For a scheduled delivery of a particular system, use one of the examples above.

## A complete scheduled example (PowerShell 7)

A nightly job: export, send, wait, log. The export step is specific to your source system and is a placeholder here.

```powershell
$base    = 'https://atr-api.example.com'
$headers = @{ 'X-Api-Key' = $env:ATR_API_KEY }
$systemId = 3
$file = 'D:\Exports\lims-audit-trail.csv'     # produced by the source system's own export

$job = Invoke-RestMethod -Method Post -Headers $headers `
    -Uri "$base/api/ScanProcessing/scan?systemId=$systemId" `
    -Form @{ file = Get-Item $file }

do {
    Start-Sleep -Seconds 10
    $status = Invoke-RestMethod -Headers $headers -Uri "$base/api/ScanProcessing/scan/$($job.jobId)"
} while ($status.status -in 'Queued', 'Processing')

$line = '{0:o};{1};{2};job {3};{4};scan {5}' -f (Get-Date).ToUniversalTime(),
        $systemId, (Split-Path $file -Leaf), $job.jobId, $status.status, $status.scanId
Add-Content -Path 'D:\Exports\delivery-log.csv' -Value $line

if ($status.status -eq 'Failed') { throw "Review failed: $($status.errorMessage)" }
```

Run it from Task Scheduler (or cron with the Python equivalent) under a service account that can read the export folder and read the API key from a protected location.

## Frequently asked questions

**What field name does the file need?** `file`.

**Which file types are accepted?** `.csv`, `.xml` and `.json`, decided by the extension.

**What is the maximum file size?** About 736 MB; larger requests are refused. For very large exports, the FTP route is the better fit.

**Why does my upload return 202 and not the scan?** Because processing is queued for the Worker Service. Use `GET /api/ScanProcessing/scan/<jobId>` for the result.

**My job stays `Queued`. Why?** Either jobs ahead of it are still being processed (they run one at a time), or no Worker Service is running next to the API.

**Can I get the findings through this API?** No. Open the scan in the web application, or use the read-only MCP server.

**Is there a Swagger page?** Only in development environments. In production, this article and the Technical Manual are the reference.

**Can I use the same key for the MCP server?** No. The two key pools are separate by design.

## Summary

Two calls are enough to connect almost any system: `POST` the file with an `X-Api-Key` and the `systemId`, keep the `jobId`, and `GET` the status until it says `Completed` or `Failed`. Around those calls, the quality of the integration is decided by the things the API cannot do for you: sending each export once, keeping a delivery log, failing loudly, and protecting the key.
