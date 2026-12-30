# EDI 837P Ingestion

A .NET 10 background service that polls a directory and/or an S3 bucket for X12 837P (professional claim) files, validates them with EdiFabric, and stores them in SQL Server Express using Entity Framework Core.

## Prerequisites

- .NET 10 SDK
- SQL Server Express
- An EdiFabric license key (a trial key works). See [EdiFabric licensing](https://www.edifabric.com/docs/edifabric-net/licensing.html)
- EF Core CLI tools: `dotnet tool install --global dotnet-ef --version "10.*"`
- For S3 only: Python with moto (`python -m pip install "moto[server]"`) and the AWS CLI (`winget install Amazon.AWSCLI`)

## Setup

The examples use PowerShell and start in the `michael-g/` folder.

1. Build:

   ```powershell
   dotnet build EDI837.slnx
   ```

2. Create the settings files. In both `src/EDI837.ConsoleApp` and `src/EDI837.Data.Sql.EfCore`, copy `appsettings.Development.example.json` to `appsettings.json` and set the connection string for your SQL Server instance.

3. Set the license key. In `src/EDI837.ConsoleApp`, copy `.env.sample` to `.env` and add your key, or set the `EDIFABRIC_KEY` environment variable.

4. Create the database:

   ```powershell
   cd src/EDI837.Data.Sql.EfCore
   dotnet ef database update
   cd ../..
   ```

5. Create the inbox folder:

   ```powershell
   New-Item -ItemType Directory -Force samples/inbox
   ```

## Run with a directory

```powershell
cd src/EDI837.ConsoleApp
dotnet run
```

Run from this folder so `appsettings.json` is found. In a second terminal, from `michael-g/`, add a file:

```powershell
Copy-Item samples/837P.edi samples/inbox/
# or generate random claims
.\scripts\Initialize-TestData.ps1 -Directory samples/inbox -Count 3
```

The service sweeps immediately and then on each interval. Handled files move to `processed/` or `failed/` under the source directory. Stop it with Ctrl+C.

## Run with S3 (moto)

1. Start moto in its own terminal:

   ```powershell
   python -m moto.server -p 5000
   ```

2. Create the buckets (repeat after restarting moto):

   ```powershell
   .\scripts\Initialize-TestData.ps1 -Bucket test-bucket -Count 0
   ```

3. Set `AWS:IsEnabled` to `true` and start the service.

4. Upload claims:

   ```powershell
   .\scripts\Initialize-TestData.ps1 -Bucket test-bucket -Count 3
   ```

Handled objects move to the `processed` or `failed` bucket.

If PowerShell blocks the script, run `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` first.

## Output

After each sweep that finds files, a summary is printed for each source: files found, failed files, transactions, duplicate transactions, claims added, duplicate claims and the duplicate patient control numbers. Errors are printed as they occur.

A failed file is not included in the transaction and claim totals, even if some of its transactions were saved before the failure.

## Configuration

Settings can come from `appsettings.json`, environment variables (use `__` in place of `:`) or the command line (`--Key value`).

| Setting | Default | Notes |
|---|---|---|
| `ConnectionStrings:HIPAA_5010` | none | Required |
| `EDIFABRIC_KEY` or `--edifabric-key` | none | Required. The command-line key overrides the stored one |
| `CACHE_REFRESH_RATE_MINUTES` | 3600 | 10 to 3600 |
| `ValidationLevel` or `VALIDATION_LEVEL` | 2 | SNIP level 1 to 4. Unrecognized values use 2 |
| `IntervalSeconds` | 10 | 10 to 3600 |
| `FileSystem:IsEnabled` | false | |
| `FileSystem:SourceDirectory` or `--source-directory` | none | Required if enabled |
| `FileSystem:BatchLimit` | 10 | 1 to 10 files per sweep |
| `AWS:IsEnabled` | false | |
| `AWS:ServiceURI` | `http://127.0.0.1:5000` | |
| `AWS:AccessKey`, `AWS:SecretKey`, `AWS:BucketName` | none | Required if enabled |
| `AWS:BatchLimit` | 1 | 1 to 10 objects per sweep |

Do not commit `appsettings.json`, `.env` files or keys.

## Tests

```powershell
dotnet test EDI837.slnx
```

The tests cover ingestion, license handling and both the file and S3 sources. They do not need a database.

## Architecture

See [docs/architecture.md](docs/architecture.md).

## Data sensitivity

837 files carry protected health information. The raw file and claim details are not encrypted by this application, so use test data only unless storage is secured.

## Scope

Only 837P is processed.