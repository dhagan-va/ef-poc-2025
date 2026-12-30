# Architecture

A background service ingests X12 837P files from a directory or an S3 bucket, validates each transaction and stores it in SQL Server.

## Projects

```mermaid
graph TD
    ConsoleApp --> Services
    ConsoleApp --> FileSystem[Services.File]
    ConsoleApp --> AWS[Services.AWS]
    ConsoleApp --> Common
    Services --> Repositories[Data.Repositories]
    Services --> Common
    FileSystem --> Common
    AWS --> Common
    Repositories --> EfCore[Data.Sql.EfCore]
    Repositories --> Common
```

| Project | Responsibility |
|---|---|
| `EDI837.ConsoleApp` | Host, polling service, application settings, output |
| `EDI837.Services` | Ingestion workflow, EdiFabric access, 837P mapper |
| `EDI837.Services.File` | Reads and moves files in a directory |
| `EDI837.Services.AWS` | Reads and moves S3 objects |
| `EDI837.Common` | Models, interfaces, `Result`, configuration extension |
| `EDI837.Data.Repositories` | Persistence and duplicate detection |
| `EDI837.Data.Sql.EfCore` | DbContext, entities, migrations |

## Ingestion flow

1. `AppHostedService` loads the EdiFabric license, then sweeps on a timer.
2. Each enabled `IEdi837SourceSystemService` returns a batch of candidates (name, source and raw bytes).
3. `Edi837IngestionService` parses each candidate in memory and validates each 837P transaction at the configured SNIP level (1 to 4, default 2).
4. `TS837PMapper` maps it to the domain model, and `Edi837Repository` removes duplicates and saves it.
5. The source marks the candidate as handled, moving it to `processed` or `failed`.
6. `BatchSummary` accumulates each result, and one summary is printed for each source's batch.

## Patterns

- The ingestion flow depends on `IEdi837SourceSystemService`, so it does not know where a file came from. A new source is a new implementation and registration.
- Sources are singletons. Each candidate is ingested in its own scope, with its own DbContext.
- Services return `Result` or `Result<T>` to report success or failure.
- An error in one source is logged and does not stop the others. A locked file is left for the next sweep.

## Database

| Table | Contents |
|---|---|
| `Edi837Transaction` | Envelope identifiers, BHT data, file name, raw X12 content |
| `Edi837Claim` | Key claim fields and the parsed claim as JSON |

A transaction has many claims. Deleting a transaction deletes its claims.

### Duplicate handling

| Record | Unique on |
|---|---|
| Transaction | Sender ID, receiver ID, ISA control number, ST control number, BHT03 |
| Claim | Billing NPI, patient control number, statement-from date, claim frequency code |

A duplicate transaction is not saved again. In a new transaction, duplicate claims are skipped and reported.

## Design decisions

- Raw X12 is kept for traceability, and claim JSON keeps details that have no column of their own.
- Duplicate rules are checked in code and backed by unique indexes.

## Limitations

- Only 837P is processed.
- Each transaction is saved separately, so a later failure leaves earlier ones saved.
- A candidate that fails for a temporary reason, such as a database outage, is also moved to `failed` and must be moved back to retry.
- Sources are processed one after another, and candidates one at a time.
- Run one instance per source. Two instances could pick up the same file.
- A claim with no line service date gets the minimum date as its statement-from date.
- Raw content and claim JSON can contain protected health information and are not encrypted by the application.

## Next steps

- Add test files that fail at each SNIP level.