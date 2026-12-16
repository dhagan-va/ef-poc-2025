# EdiConsole

Ingests HIPAA 837P files with EdiFabric into SQL Server Express. Each run reads every file in a folder, validates it,
and saves it with its claims (accepted) or with its validation issues (rejected).

## Before the first run

### 1. The .NET 10 SDK

The app targets .NET 10 (`net10.0`). `global.json` asks for SDK 10.0.100 or any later 10.0.x, so you need a .NET 10 SDK
installed. Check it from `vicente-m/`:

```powershell
dotnet --version   # must print 10.0.x; global.json picks it even if newer SDKs are installed
```

### 2. EdiFabric serial key

It is never committed; store it in User Secrets once:

```powershell
cd src/EdiConsole
dotnet user-secrets set "EdiFabric:SerialKey" "<your key>"
```

On a machine without User Secrets (e.g. CI), set the `EdiFabric__SerialKey` environment variable instead.

### 3. The database

You need SQL Server Express running locally as `.\SQLEXPRESS`, with Windows authentication. The connection string is
`ConnectionStrings:EdiDb` in `appsettings.Development.json`; override it with the `ConnectionStrings__EdiDb`
environment variable for another server.

Create the database (`EdiIngestion`) from the migrations, from `vicente-m/`:

```powershell
dotnet tool restore                                         # installs dotnet-ef 10.0.15, pinned in .config/dotnet-tools.json
dotnet dotnet-ef database update --project src/EdiConsole   # creates the database, or applies new migrations
```

If the database is missing or out of date, the app stops at startup and prints this command.

## Running the app

The app processes the `*.edi` files of one folder, set by `FileSource:Folder`.
The default (`appsettings.Development.json`) is `samples`, which works when you run from `vicente-m/`:

```powershell
cd vicente-m
dotnet run --project src/EdiConsole
```

`dotnet run` needs a project, not a solution, so from `vicente-m/` pass `--project src/EdiConsole`.

### What a run does

Each file ends with one outcome:

| Outcome | When | What is saved |
|---|---|---|
| `Accepted` | the envelope (ISA, GS, GE, IEA) is valid, and every transaction in the file is a valid 837P | the file and its claims |
| `Rejected` | anything is wrong: a validation error, another transaction type, unreadable or empty | the file and its issues, no claims |
| `Duplicate` | the same bytes were ingested before (accepted or rejected) | nothing |

All or nothing: one problem anywhere in a file rejects the whole file. A second run over the same folder reports every
file as `Duplicate`.

The exit code is 1 when a startup check fails, a file can't be processed (`FAILED`), or the list of files can't be
read; otherwise it's 0, even when files are rejected. Ctrl+C stops a run cleanly: the file in progress is saved whole
or not at all, the app prints `Cancelled.`, and the exit code is 130. Run again to process the rest: the files already
done come back as `Duplicate`.

### Using another folder

A relative path is resolved against the folder you run the command from; an absolute path works anywhere.

| How | Example | Lasts |
|---|---|---|
| Command-line argument (after `--`) | `dotnet run --project src/EdiConsole -- --FileSource:Folder=C:\edi\inbox` | this run |
| Environment variable, PowerShell | `$env:FileSource__Folder = "C:\edi\inbox"` | this terminal session |
| Environment variable, bash | `export FileSource__Folder=/c/edi/inbox` | this terminal session |
| `appsettings.Development.json` | `"FileSource": { "Folder": "C:\\edi\\inbox" }` | until changed |

If several are set, the command line wins over the environment variable, which wins over `appsettings`.

### Running from the project folder

From `src/EdiConsole`, plain `dotnet run` works, but `samples` would point to `src/EdiConsole/samples`.
Point it at the samples two levels up:

```powershell
cd src/EdiConsole
dotnet run -- --FileSource:Folder=..\..\samples
```

If the folder doesn't exist, the app stops and prints the full path it tried.

### Other settings

| Setting | Default | What it decides |
|---|---|---|
| `FileSource:SearchPattern` | `*.edi` | which files in the folder are read; subfolders are not searched |
| `Ingestion:SnipLevel` | `4` | how strictly files are validated, from SNIP level 1 to 7 |
| `Ingestion:StopOnEnvelopeIssues` | `true` | whether a bad envelope stops a file before its transactions are validated |
| `Ingestion:RequireBillingNpi` | `true` | whether a billing provider must send its NPI |
| `Partner:Envelope` | the reference guide's values | the receiver's envelope values, checked at SNIP level 7 |

The last four are in `appsettings.json`. Each can be changed the same ways as the folder (above); for one run, add it
after `--`, as in the examples below.

#### `Ingestion:SnipLevel`

EdiFabric validates each transaction at this level, or at 4 above it, the highest it offers. On top of that, each
level adds:

| From level | Also checked |
|---|---|
| 1 | the envelope's X12 syntax |
| 2 | HIPAA's envelope values, for example ISA12 `00501` and GS08 `005010X222A1` |
| 3 | the billing provider's NPI (`Ingestion:RequireBillingNpi`, below) |
| 5 | places of service (CLM05-1, SV105), ICD-10-CM diagnoses (HI) and HCPCS procedures (SV101-2), against the lists in `src/EdiConsole/CodeSets`, which hold only the codes the samples use |
| 7 | the partner's envelope values (`Partner:Envelope`, below) |

```powershell
dotnet run --project src/EdiConsole -- --Ingestion:SnipLevel=1
```

#### `Ingestion:StopOnEnvelopeIssues`

Decides what happens when a file's envelope (ISA, GS, GE, IEA) has issues. The file is rejected either way; the
setting decides what its report holds:

| Value | The report holds |
|---|---|
| `true` | the envelope's issues only; the transactions aren't validated |
| `false` | the transactions' issues too: a complete report for a sender who is fixing a file |

```powershell
dotnet run --project src/EdiConsole -- --Ingestion:StopOnEnvelopeIssues=false
```

#### `Ingestion:RequireBillingNpi`

A policy of ours, not a SNIP check, applied from SNIP level 3. It decides what happens to a file whose billing
provider sends no NPI (2010AA NM108 `XX` and NM109):

| Value | The file is |
|---|---|
| `true` | rejected |
| `false` | accepted, and the NPI is stored as null |

Below level 3, such a file is accepted either way.

```powershell
dotnet run --project src/EdiConsole -- --Ingestion:RequireBillingNpi=false
```

#### `Partner:Envelope`

The partner profile: the envelope values of the receiver the app ingests for, checked from SNIP level 7. It holds the
values of the reference guide in [docs/Phase 3 Plan.md](docs/Phase%203%20Plan.md):

| Element | Value |
|---|---|
| ISA01, ISA03 | `00` |
| ISA07 | `30` |
| ISA08 | `161264154` |
| ISA11 | `^` |
| ISA16 | `:` |
| GS03 | `161216454` |

- **Only these elements can be listed.** Any other stops the run at startup.
- **One receiver, any number of senders.** There's one profile, and it holds none of the sender's values (ISA05,
  ISA06, GS02). At level 7, a file addressed to another receiver is rejected.
- **The samples don't pass level 7.** None is addressed to that receiver: `837p-sample.edi` gets 3 rows, for ISA07,
  ISA08 and GS03.

```powershell
dotnet run --project src/EdiConsole -- --Ingestion:SnipLevel=7
```

## Logging

A run writes to two places:

| Output | Goes to | What it holds |
|---|---|---|
| The run report | stdout | The database and folder used, one line per file (outcome and counts), a summary |
| The logs | stderr | Warnings and errors by default, e.g. why the database check failed, or a file that failed, with its stack trace |

Because they're separate, `dotnet run --project src/EdiConsole > report.txt` captures only the report, and the logs
stay on screen.

The logs are standard .NET logging (`ILogger`), set in the `Logging` section of `appsettings.json`. To see more,
raise the level for one run:

```powershell
dotnet run --project src/EdiConsole -- --Logging:LogLevel:EdiConsole=Information
```

Each level adds to the one before it:

- **`Information`:** "run started", one line per file (outcome, claim and issue counts, elapsed ms), duplicates
  skipped, and "run finished".
- **`Debug`:** every step of every file:
  - bytes read and SHA-256
  - each item the EDI reader yields (ISA, GS, the transactions with their control numbers, GE, IEA)
  - each transaction's result: mapped, invalid with its issue count, or not processed
  - the decision, and the `IngestedFiles.Id` it was saved as

Like any setting, the level can also come from an environment variable:

```powershell
$env:Logging__LogLevel__EdiConsole = "Information"
```

EF Core logs at `Warning` unless you raise `Microsoft.EntityFrameworkCore` the same way.

A log line is one line, timestamped, with its source and event ID. While a file is processed, every line also names
the file (after `=>`), whichever class wrote it:

```
08:35:25 dbug: EdiConsole.Ingestion.IngestionService[305] => 837-sample-file.edi Transaction 1239 valid: 2 claim(s) mapped
08:34:36 fail: EdiConsole.Ingestion.FolderIngestion[203] => locked.edi File locked.edi failed after 6 ms System.IO.IOException: ...
```

Each event has a stable ID and a name, for example `203` and `FileFailed`, so a log platform can filter on them. IDs are
grouped by area: 1xx database check, 2xx folder run, 3xx one file, 4xx EDI reader, 5xx file source check. What each
event means, and what to do about it, is in [docs/log-events.md](docs/log-events.md).

A stack trace is flattened onto that line too. For the usual multi-line layout, add
`--Logging:Console:FormatterOptions:SingleLine=false`.

The logs never contain claim data: only file names, outcomes, counts and timings. What happened to each file,
including every validation issue, is kept in the database (see below).

## Looking at the results

With `sqlcmd` (`-E` Windows sign-in, `-C` trust the local server's self-signed certificate, `-d` database,
`-W` trim the padding):

```powershell
sqlcmd -S .\SQLEXPRESS -E -C -W -d EdiIngestion -Q "SELECT Id, FileName, Status, ClaimCount, ErrorCount FROM IngestedFiles"
sqlcmd -S .\SQLEXPRESS -E -C -W -d EdiIngestion -Q "SELECT IngestedFileId, Segment, SegmentPosition, Code, Message FROM ValidationIssues"
sqlcmd -S .\SQLEXPRESS -E -C -W -d EdiIngestion -Q "SELECT IngestedFileId, PatientControlNumber, TotalCharge, Patient_Name_LastOrOrganizationName FROM Claims"
```

Or connect a GUI (the SQL Server extension for VS Code, or SSMS) to `.\SQLEXPRESS` with Windows authentication and
"trust server certificate".

To ingest the same files again, start from an empty database:

```powershell
dotnet dotnet-ef database drop --project src/EdiConsole --force
dotnet dotnet-ef database update --project src/EdiConsole
```
