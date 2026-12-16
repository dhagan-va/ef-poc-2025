# `ValidationIssue`: from EdiFabric's error tree to one row per problem

> How the columns of [`ValidationIssue`](../src/EdiConsole/Domain/Tracking/ValidationIssue.cs) were derived from the errors EdiFabric reports, and how
> every other problem in the ingestion pipeline is stored in the same kind of row.
>
> Property names come from EdiFabric 11.1.0, read by reflection. Every example row is real: it was stored by ingesting
> [`samples/`](../samples) at SNIP level 4 (2026-11-17).
>
> **Related**, in local notes outside the repository: `EdiFabric-Validation-Errors.md` (the full tour of EdiFabric's
> error tree) and `Validation-Layer-Design.md` (the design of the envelope checks).

1. [The tree EdiFabric reports](#1-the-tree-edifabric-reports)
2. [The three levels side by side](#2-the-three-levels-side-by-side)
3. [The flattened table](#3-the-flattened-table)
4. [Telling the level from the nulls](#4-telling-the-level-from-the-nulls)
5. [Other problems in the pipeline](#5-other-problems-in-the-pipeline)
6. [Duplicates: no rows at all](#6-duplicates-no-rows-at-all)
7. [Envelope rows](#7-envelope-rows)
8. [Rows from our transaction rules](#8-rows-from-our-transaction-rules)

## 1. The tree EdiFabric reports

When a transaction fails `IsValid(out MessageErrorContext result, settings)`, `result` describes what's wrong as a tree,
with one level per X12 building block: the transaction, its segments, and their data elements.

```
MessageErrorContext                 the transaction (ST…SE)
 ├─ Codes        [...]              ← what's wrong with the transaction as a whole
 └─ Errors
     ├─ SegmentErrorContext         one segment with a problem
     │   ├─ Codes   [...]           ← what's wrong with the segment as a whole
     │   └─ Errors
     │       ├─ DataElementErrorContext   one element with a problem
     │       │   └─ Code               ← what's wrong with that element (ONE code)
     │       └─ ...
     └─ SegmentErrorContext ...
```

- A problem can sit at any level: a list of codes on the transaction, a list on each segment, exactly one code on each
  element.
- A segment can be in the tree with no codes of its own, only to hold its elements (`SBR` in §4).

## 2. The three levels side by side

Each column is one class of the tree, with every public property it has (11, 9 and 8). The highlighted ones reach
`ValidationIssue`.

| | `MessageErrorContext`<br>the transaction | `SegmentErrorContext`<br>one segment | `DataElementErrorContext`<br>one element |
|---|---|---|---|
| **Where** | ✅ **`ControlNumber`** (ST02) → `TransactionSetControlNumber` ¹ | ✅ **`Name`** → `Segment`<br>✅ **`Position`** → `SegmentPosition`<br>✅ **`LoopId`** → `LoopId` | ✅ **`Position`** → `ElementPosition`<br>📝 **`ComponentPosition`** → into `Message`<br>📝 **`Name`** → into `Message` |
| **What** | ✅ **`Codes`** (a list) → `Code`, one row per code ² | ✅ **`Codes`** (a list) → `Code`, one row per code | ✅ **`Code`** (just one) → `Code` |
| **Text** | `Message`: not used; the row gets ours instead | ✅ **`Message`** → `Message` | 📝 **`Message`** → into `Message` |
| **Children** | ↳ **`Errors`**: its segments | ↳ **`Errors`**: its elements | none: the bottom of the tree |
| **Not used** | `Name` · `HasErrors` · `Edition` · `Release` · `Index` · `ValidatedSegmentsCount` · `SpecRef` | `Value` · `SpecType` · `SpecRef` | `Value` · `RepetitionPosition` · `IsSituational` |

✅ copied into its own column · 📝 folded into `Message`, e.g. `SBR08 (data element 584): …`, or `CLM05-3` for a
component · ↳ walked to reach the next level, not stored

¹ The validator reads ST02 from the transaction's own `ST` segment and keeps `ControlNumber` as the fallback. Both
hold the same ST02.<br>
² Except `MessageWithErrors`, EdiFabric's "this message has errors" summary, which would only repeat the other rows.

**What's kept is exactly one row's worth of columns:**

- **where**, 5 fields → `TransactionSetControlNumber`, `Segment`, `SegmentPosition`, `LoopId`, `ElementPosition`
- **what**, the code from whichever level → `Code`
- **text** for people → `Message`

**Who reads a row:** it may be sent to the client that sent the file. So `Code` and `Message` talk about X12 and HIPAA
only: segments, elements, loops, control numbers, guide IDs. They never name EdiFabric, its reader's codes, .NET
exceptions or our classes. EdiFabric's validation codes and messages are kept because they describe the X12, such as
`InvalidCodeValue` and "Invalid EDI code MC". What only we need goes to the [log](log-events.md) instead: the reader's
own words (event 403), and the exception when `IsValid` fails (601).

**Why the rest is dropped:**

- `Value` (segment and element) is raw text from the file and can hold patient data (names, birth dates). When it
  matters, EdiFabric's message already quotes it: "Invalid EDI code MC".
- `ComponentPosition` and the element's `Name` (its data element number, e.g. `584`) are rarely needed, so they live in
  `Message` instead of columns of their own.
- The transaction's `Name` is always `837` here, and `HasErrors` repeats the `false` that `IsValid` returned.
- The rest are EdiFabric internals (`SpecType`, `SpecRef`, `Index`, `Edition`, `Release`, `ValidatedSegmentsCount`)
  or details rarely needed to fix a file (`RepetitionPosition`, `IsSituational`).

## 3. The flattened table

One row per problem. Each row also carries what its parent nodes know (↓), so it can be read on its own, without the
tree.

| Column | SQL type | Transaction-level row | Segment-level row | Element-level row |
|---|---|---|---|---|
| `Id` | `bigint`, identity | ● | ● | ● |
| `IngestedFileId` | `bigint`, FK → `IngestedFiles` | ● its file | ● its file | ● its file |
| `TransactionSetControlNumber` | `nvarchar(9)`, nullable | ● ST02 | ↓ ST02 | ↓ ST02 |
| `PatientControlNumber` | `nvarchar(38)`, nullable | — | — | — |
| `Segment` | `nvarchar(3)`, nullable | — | ● `Name` | ↓ its segment's `Name` |
| `SegmentPosition` | `int`, nullable | — | ● `Position` | ↓ its segment's `Position` |
| `LoopId` | `nvarchar(50)`, nullable | — | ● `LoopId` (`""` → null) | ↓ its segment's `LoopId` |
| `ElementPosition` | `int`, nullable | — | — | ● `Position` |
| `Code` | `nvarchar(100)`, required | ● a `MessageErrorCode` | ● a `SegmentErrorCode` | ● a `DataElementErrorCode` |
| `Message` | `nvarchar(2000)`, required | ● ours: `Transaction set 0001: …` | ● EdiFabric's (ours if blank) | ● the location + EdiFabric's: `SBR08 (data element 584): …` |
| **Rows per node** | | one per code in `Codes` | one per code in `Codes`: **none** if it has no codes | one |

● filled from this level · ↓ copied down from the parent · — null

`PatientControlNumber` is the claim's CLM01, as on `Claims`. EdiFabric's rows leave it null: its error objects don't
name the claim. Our own rules fill it when the issue is inside a claim or one of its service lines (see
[Where an issue points](Phase%203%20Plan.md#where-an-issue-points)).

The code that flattens the tree is `ToIssues` in [`EdiFabricValidator`](../src/EdiConsole/Validation/EdiFabricValidator.cs), with
one `foreach` per level. A file's `ErrorCount` ([`IngestedFile`](../src/EdiConsole/Domain/Tracking/IngestedFile.cs)) is its number of rows.

## 4. Telling the level from the nulls

`837-sample-file-unexpected-segment.edi` has three problems in one transaction (ST02 `0001`), one at each level:

```
MessageErrorContext   ControlNumber "0001"
 ├─ Codes [SegmentsCountNotMatching]                          → row 1
 └─ Errors
     ├─ SegmentErrorContext   Name "SBR", Position 12, LoopId "2000B"
     │   ├─ Codes []                                          → no row: SBR is only there for its element
     │   └─ Errors
     │       └─ DataElementErrorContext   Position 8
     │           └─ Code InvalidCodeValue                     → row 2
     └─ SegmentErrorContext   Name "PRV", Position 22, LoopId ""
         ├─ Codes [UnexpectedSegment]                         → row 3
         └─ Errors []
```

They're stored as three rows:

| Id | `TransactionSetControlNumber` | `Segment` | `SegmentPosition` | `LoopId` | `ElementPosition` | `Code` | `Message` |
|---|---|---|---|---|---|---|---|
| 1 | `0001` | *null* | *null* | *null* | *null* | `SegmentsCountNotMatching` | Transaction set 0001: SegmentsCountNotMatching. |
| 2 | `0001` | `SBR` | `12` | `2000B` | `8` | `InvalidCodeValue` | SBR08 (data element 584): Invalid EDI code MC . |
| 3 | `0001` | `PRV` | `22` | *null* | *null* | `UnexpectedSegment` | Segment PRV\*PE\*PXC is not allowed in this position. Ensure that the segment ID and the EDI codes in positions 1 and 2, if any, match the specification. |

To find a row's level, read three columns, the **key**. The deeper the problem sits in the tree, the more of them are
filled:

| Row | `TransactionSetControlNumber` | `Segment` | `ElementPosition` | Level |
|:-:|:-:|:-:|:-:|---|
| 1 | ■ | □ | □ | transaction |
| 3 | ■ | ■ | □ | segment |
| 2 | ■ | ■ | ■ | element |

■ filled · □ null

Two columns are not part of the key:

- `SegmentPosition` is always filled together with `Segment`, so it adds nothing.
- **`LoopId` is null whenever the segment belongs to no loop.** Row 3 is a segment-level row, yet its `LoopId` is
  null: EdiFabric couldn't place the unexpected `PRV` in any loop. A null `LoopId` doesn't mean "transaction level".

## 5. Other problems in the pipeline

EdiFabric's validator isn't the only place where a file can go wrong.
[`IngestionService`](../src/EdiConsole/Ingestion/IngestionService.cs) stores every other problem as a `ValidationIssue` too, so all
of a rejected file's problems are in one table:

```
IngestionService.IngestAsync(file)                           Code stored
│
├─ Read the bytes and hash them (SHA-256)
├─ Dedupe: is that hash already stored?
│     └─ yes → Duplicate: stop here, nothing is saved (§6)
│
├─ Parse: EdiFabricParser reads the whole file, nested as interchanges, groups and transactions
│     ├─ ISA, GS, GE, IEA .................................. no issue: kept; the first ISA13, ISA15 → IngestedFiles
│     ├─ an 837P ........................................... on to Validate
│     ├─ another transaction (837I, 837D) .................. UnsupportedTransaction
│     ├─ something EdiFabric can't read (the 275) .......... Unreadable
│     ├─ anything else, or an item with nowhere to go ...... UnexpectedItem
│     └─ no items at all (an empty file) ................... EmptyFile
│
├─ Judge the envelope: EnvelopeValidator, before any transaction (§7)
│     ├─ no ISA at all (a CSV) ............................. InterchangeHeaderMissing
│     ├─ an element wrong, e.g. GS04 210929 ................ EdiFabric's element codes
│     ├─ from SNIP 2, off HIPAA's list (ISA12 00204) ....... InvalidCodeValue
│     ├─ a trailer missing, or not matching its header ..... §7's codes
│     ├─ from SNIP 2, ST03 not its group's GS08 ............ ImplementationReferenceMismatch
│     └─ any issue? by default, stop: no transaction is validated or mapped
│
├─ Validate the 837P: TransactionValidator
│     ├─ EdiFabric's IsValid: invalid ...................... EdiFabric's codes (§1–§4)
│     ├─ IsValid throws instead (SNIP 3–4) ................. NotValidated, and our rules don't run
│     └─ then our rules, in one walk ....................... their own codes (§8)
│
├─ Map it to claims: ClaimMapper
│     └─ a value the model needs is missing ................ UnmappableTransaction
│
└─ Decide and save
      any issue? → Rejected: the file + its issues (claims mapped so far are dropped)
      none?      → Accepted: the file + its claims
```

How each of our own codes fills the row:

| Code | Found in | Written by | `TransactionSetControlNumber` | `Segment`…`ElementPosition` | Example from the samples |
|---|---|---|---|---|---|
| `UnsupportedTransaction` | Parse | [`ParsedFileBuilder`](../src/EdiConsole/Parsing/ParsedFileBuilder.cs), as a [`ParseProblem`](../src/EdiConsole/Parsing/ParseProblem.cs) the facade copies | the transaction's ST02 | null | `837i-sample.edi`, ST02 `987654`: "Transaction set 987654 (837, 005010X223A2) isn't supported: only 837P (005010X222A1) is accepted." |
| `Unreadable` | Parse | `ParsedFileBuilder`, as a `ParseProblem`, in words chosen by the reader's code; log event 403 keeps the reader's own | ST02 if EdiFabric found one, else null | null | `sample_275_with_attachment.edi`, ST02 `0001`: "Transaction set 0001 (275, 005010X215) isn't supported: only 837P (005010X222A1) is accepted." (the reader: `InvalidSpecOrAssembly`, no template for the 275) |
| `UnexpectedItem` | Parse | `ParsedFileBuilder`, as a `ParseProblem` | null | null | none: a safety net for an item with nowhere to go, such as a GE with no GS before it ("GE 101 has no GS before it."), or one the parser has no case for ("The file has content that couldn't be processed."; log event 402 names its type) |
| `EmptyFile` | after Parse | `IngestionService`, when the parser found nothing at all | null | null | `TestClaimPaymentEmpty.edi`: "The file contains no transaction sets." |
| `NotValidated` | Validate | [`EdiFabricValidator`](../src/EdiConsole/Validation/EdiFabricValidator.cs), when EdiFabric's `IsValid` throws instead of reporting errors. The row says only that; log event 601 (`ValidatorFailed`) carries the exception and its stack trace | the transaction's ST02 | null | a copy of `837p-sample.edi` without claim 1000A's LX, at SNIP 4: "Transaction set 1239 couldn't be validated." |
| `UnmappableTransaction` | Map | `IngestionService`, when [`ClaimMapper`](../src/EdiConsole/Mapping/ClaimMapper.cs) throws `InvalidDataException` | the transaction's ST02 | null | none: a safety net for a valid 837P that lacks a value the model needs. The message names it, e.g. "2010AA REF02 (billing provider tax ID) is missing." The NPI and the member ID aren't such values: the guide marks them situational, so the model stores them as null |

The `UnsupportedTransaction` and `Unreadable` examples come from a run at SNIP 1. At the default level 4, those two
files have GS08 values that aren't on HIPAA's list, so they stop at the envelope and store only envelope rows (§7).

None of these problems points at a segment or an element, so they only use the top of the row: **with ST02 they look
like transaction-level rows; without it, they point at the file as a whole.** The shape can't tell `UnsupportedTransaction`
(ours) from `SegmentsCountNotMatching` (EdiFabric's), so **`Code` is what tells the source apart**: these six codes,
the envelope's (§7) and our rules' (§8) are ours, and any other code is EdiFabric's. That's why `Code` is a string and not an enum.

The full key, with the file level and the envelope added:

| `TransactionSetControlNumber` | `Segment` | `ElementPosition` | Points at | Codes |
|:-:|:-:|:-:|---|---|
| any | `ISA`, `IEA`, `GS` or `GE` | any | **the envelope** (§7) | the envelope's codes; EdiFabric's element codes |
| □ | □ | □ | **the file**: no transaction identified | `EmptyFile`, `UnexpectedItem`; `Unreadable` when no ST02 was found |
| ■ | □ | □ | **one transaction** | EdiFabric's transaction codes, `UnsupportedTransaction`, `Unreadable`, `NotValidated`, `UnmappableTransaction` |
| ■ | ■ | □ | **one segment** | EdiFabric's segment codes; our rules' missing segments (§8) |
| ■ | ■ | ■ | **one element** | EdiFabric's element codes; our rules' codes (§8) |

The same rule in SQL:

```sql
SELECT Id, Code,
       CASE WHEN Segment IN ('ISA', 'IEA', 'GS', 'GE')  THEN 'envelope'
            WHEN TransactionSetControlNumber IS NULL    THEN 'file'
            WHEN Segment IS NULL                        THEN 'transaction'
            WHEN ElementPosition IS NULL                THEN 'segment'
            ELSE 'element'
       END AS Level
FROM ValidationIssues
ORDER BY Id;
```

Its output on the sample run:

```
Id  Code                      Level
1   InvalidCodeValue          envelope
2   InvalidCodeValue          envelope
3   InvalidCodeValue          envelope
4   InvalidDate               envelope
5   SegmentsCountNotMatching  transaction
6   InvalidCodeValue          element
7   UnexpectedSegment         segment
8   InvalidCodeValue          envelope
9   InvalidCodeValue          envelope
10  InvalidCodeValue          envelope
11  InvalidCodeValue          envelope
12  InvalidCodeValue          envelope
13  EmptyFile                 file
```

## 6. Duplicates: no rows at all

A duplicate is a file whose bytes (SHA-256) match a file ingested before, accepted or rejected. `IngestAsync` stops at
the dedupe step, before parsing. It never creates an `IngestedFile`, so there's no `IngestedFiles` row and no
`ValidationIssues` row:

```
samples/  (9 files, in processing order)      IngestedFiles  (8 rows)
837-sample-file-2.edi                     →   1  Rejected   4 issues   envelope: ISA07, ISA12, GS01, GS04 (§7)
837-sample-file-unexpected-segment.edi    →   2  Rejected   3 issues   the three rows of §4
837-sample-file.edi                       →   3  Accepted   2 claims   SHA-256 93cb52a64ed1…
837-sample.edi                            →   4  Rejected   1 issue    envelope: GS08 005010X224A2 (an 837D)
837i-sample.edi                           →   5  Rejected   1 issue    envelope: GS08 005010X223A2 (an 837I)
837p-sample.edi                           →   no row: Duplicate        SHA-256 93cb52a64ed1…, the same bytes as row 3
ClaimPayment.edi                          →   6  Accepted   1 claim
sample_275_with_attachment.edi            →   7  Rejected   3 issues   envelope: ISA12, GS01, GS08
TestClaimPaymentEmpty.edi                 →   8  Rejected   1 issue    EmptyFile
```

The only trace of a duplicate is its console line:

```
  837p-sample.edi                          Duplicate  already ingested: skipped
```

Why there's no row:

- **Nothing new to record.** Row 3 already says what happened to those bytes.
- **Nothing to attach an issue to.** Every `ValidationIssue` needs an `IngestedFileId`, and `IngestedFiles.Sha256` is
  unique, so a second row for the same bytes couldn't be saved.
- **It costs nothing.** The check runs before parsing, so no EdiFabric operation is spent.

Worth knowing:

- Only the first file name is stored: `837p-sample.edi` appears nowhere in the database.
- **Every empty file is a duplicate of the first one.** Row 8's hash starts with `e3b0c442…`, the SHA-256 of zero
  bytes, so any later empty file, whatever its name, is reported as `Duplicate`, not `EmptyFile`.
- The only other outcome without rows is a file that **FAILED**: an exception such as an I/O or database error. Nothing
  is stored for it (the save is a single `SaveChanges`), so the next run tries it again.

## 7. Envelope rows

Before any transaction is validated, [`EnvelopeValidator`](../src/EdiConsole/Validation/Envelope/EnvelopeValidator.cs)
judges the envelope: each interchange (ISA…IEA) and each functional group (GS…GE) in it. Its rows use the same
columns, in a way that keeps them recognisable:

| Column | In an envelope row |
|---|---|
| `Segment` | `ISA`, `IEA`, `GS` or `GE`, always: that's the marker. No other row has these values, because EdiFabric's `IsValid` only sees ST…SE |
| `ElementPosition` | the element at fault (2 for IEA02, 8 for GS08); null when a whole segment is missing, and for a repeated ST02 |
| `TransactionSetControlNumber` | null, except for a repeated ST02 and an ST03 that doesn't match GS08, which name the transaction |
| `SegmentPosition`, `LoopId` | null: they describe places inside a transaction |
| `Message` | what's wrong, naming the interchange (ISA13) and, for a group, the group (GS06) |

**A problem inside one element** keeps EdiFabric's element code, as a transaction's rows do.
[`EnvelopeSegmentCheck`](../src/EdiConsole/Validation/Envelope/EnvelopeSegmentCheck.cs) calls EdiFabric's
`Validate()` on each ISA, GS, GE and IEA, one segment at a time. The examples come from the sample run (2026-12-09):

| From | `Validate()` checks | Example |
|---|---|---|
| SNIP 1 | every element is present, has the right length and type (number, date, time), and holds a code from X12's list | `837-sample-file-2.edi`, `GS`, 4, `InvalidDate`: "GS04 (data element 373): Invalid date 210929 - date format must be yyyyMMdd. Group 000000001, interchange 000000001." |
| SNIP 2 | also HIPAA's values, where HIPAA narrows X12's list: ISA05, ISA07, ISA12, ISA15, GS01, GS07, GS08 ([`HipaaEnvelopeCodes`](../src/EdiConsole/Validation/Envelope/HipaaEnvelopeCodes.cs), with its sources). The message names what HIPAA allows | `837-sample-file-2.edi`, `ISA`, 12, `InvalidCodeValue`: "ISA12 (data element I11): 00204 isn't allowed: HIPAA's 837P guide allows 00501. Interchange 000000001." |
| SNIP 7 | also the partner's values (`Partner:Envelope`): ISA01, ISA03, ISA08, ISA11, ISA16, GS03 ([`PartnerEnvelopeCodes`](../src/EdiConsole/Validation/Envelope/PartnerEnvelopeCodes.cs)). ISA07 shares its EdiFabric list with ISA05, so a rule of ours checks it ([`ReceiverQualifierRule`](../src/EdiConsole/Validation/Envelope/ReceiverQualifierRule.cs)), with the same code and the same kind of message, and only for a value HIPAA allows. The message names what the partner's guide allows | `837p-sample.edi` (2026-12-16), 3 rows: `ISA`, 8, `InvalidCodeValue`: "ISA08 (data element I07): 11111 isn't allowed: the partner's guide allows 161264154. Interchange 000000101."; `ISA`, 7, the rule's: "ISA07 (data element I05): ZZ isn't allowed: the partner's guide allows 30. Interchange 000000101."; `GS`, 3: "GS03 (data element 124): XXXXX isn't allowed: the partner's guide allows 161216454. Group 101, interchange 000000101." |

**A problem between segments** gets a code of ours
([`EnvelopeCodes`](../src/EdiConsole/Validation/Envelope/EnvelopeCodes.cs)). The examples come from edited copies of
the samples (2026-12-08) and from the tests:

| Code | `Segment`, element | When | Example message |
|---|---|---|---|
| `InterchangeHeaderMissing` | `ISA` | the reader found no ISA, so the file can't be read as X12 | a CSV: "No ISA segment was found, so the file can't be read as X12." (the reader: `ImproperEndOfFile`, in log event 403) |
| `InterchangeTrailerMissing` | `IEA` | an interchange has no IEA | "Interchange 000000101 has no IEA: the file may be cut off." |
| `InterchangeControlNumberMismatch` | `IEA`, 2 | IEA02 isn't the ISA13 it closes | "IEA02 000000999 doesn't match ISA13 000000905." |
| `GroupCountMismatch` | `IEA`, 1 | IEA01 isn't the number of groups | "IEA01 says 2 functional group(s); interchange 000000101 has 1." |
| `GroupTrailerMissing` | `GE` | a group has no GE | "Group 101 has no GE. Interchange 000000101." |
| `GroupControlNumberMismatch` | `GE`, 2 | GE02 isn't the GS06 it closes | "GE02 999 doesn't match GS06 101. Interchange 000000101." |
| `TransactionCountMismatch` | `GE`, 1 | GE01 isn't the number of transactions in the group | "GE01 says 2 transaction set(s); group 101 has 1. Interchange 000000101." |
| `DuplicateMessageControlNumber` | `GS`, with the repeated ST02 | two transactions in one group share an ST02. EdiFabric's own name for it, from its error codes | "ST02 1239 appears 2 times in group 101. Interchange 000000101." |
| `ImplementationReferenceMismatch` | `GS`, 8, with that transaction's ST02 | from SNIP 2: a transaction's ST03 names another guide than its group's GS08 | "ST03 005010X222A1 of transaction set 0001 doesn't match GS08 005010X223A2 of group 101. Interchange 000000101." |

The reader's problems outside any transaction, such as `Unreadable` for an ST with no GS ("The file can't be read: an
interchange holds content outside a functional group (GS…GE)."), count as envelope issues
too. They have no `Segment`, so the key above shows them at the file level.

Worth knowing:

- **A trailer the reader never reached isn't reported missing.** EdiFabric's reader stops at its first error, so for
  `sample_275_with_attachment.edi` it never returns the GE and IEA that follow the 275
  ([ReaderStopsTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/ReaderStopsTests.cs)). At SNIP 1 its
  only row is still `Unreadable`.
- **ST03 is compared with GS08 only for 837Ps.** The parser keeps no ST for any other transaction set: it's rejected for
  its own reason, and from SNIP 2 its GS08 is off HIPAA's list anyway. So the 275's ST03 `005010X215` against its GS08
  `008010` isn't reported; its GS08 is.
- **A bad envelope stops the file**, by default: its transactions aren't validated, so all its rows are envelope rows.
  With `Ingestion:StopOnEnvelopeIssues=false` they're validated too. A copy of
  `837-sample-file-unexpected-segment.edi` with IEA02 changed gets 1 row by default, and 4 with the setting off: the
  envelope row plus the three of §4.

## 8. Rows from our transaction rules

After `IsValid`, our rules check each 837P in one walk through it
([`TransactionValidator`](../src/EdiConsole/Validation/Transactions/TransactionValidator.cs); see
[The walk](Phase%203%20Plan.md#the-walk)). Their rows fill the same columns as EdiFabric's, so the key (§5) reads them
the same way: a missing segment is a segment row, a wrong value an element row.

| Column | In a rule's row |
|---|---|
| `TransactionSetControlNumber` | the transaction's ST02 |
| `PatientControlNumber` | the claim's CLM01 when the issue is in a claim or one of its service lines; null above, as for a subscriber |
| `Segment`, `SegmentPosition`, `LoopId` | the segment, numbered as `IsValid` numbers its errors (ST is 1), and its loop. A missing segment gets the position right after the segment before it, as `IsValid` gives one |
| `ElementPosition` | the element at fault; null for a missing segment |
| `Message` | for an element, the location first, as in EdiFabric's rows: `NM102: …` |

The codes are in [`TransactionCodes`](../src/EdiConsole/Validation/Transactions/TransactionCodes.cs). The examples come
from edited copies of `837p-sample.edi`. In the first (2026-12-11), subscriber 1 is made an organization without a DMG,
and subscriber 2 is left without a member ID. In the second (2026-12-14), claim 1000A's line points to a second
diagnosis it doesn't have (SV107 `1:2`), and claim 1001A, given a second diagnosis, points to a third (SV107 `3`). In
the third (2026-12-14, at SNIP 5), claim 1000A's line gets SV105 `98`, and claim 1001A's CLM05-1 becomes `99`. In the
fourth (2026-12-15, at SNIP 5), claim 1000A's diagnosis becomes `J0290`, and claim 1001A's line's procedure `99999`.
In the fifth (2026-12-15), the billing provider's NM108 and NM109 are removed.

| Code | SNIP | `Segment`, element | When | Example: position, loop, message |
|---|---|---|---|---|
| `SubscriberPatientNotPerson` | 4 | `NM1`, 2 | the subscriber is the patient (SBR02 = 18) but isn't a person | 13, `2010BA`: "NM102: is 2, but the subscriber is the patient (SBR02 = 18), so the subscriber must be a person (1)." |
| `SubscriberDemographicsMissing` | 4 | `DMG` | the subscriber is the patient and has no DMG | 16, `2010BA`: "DMG is missing in 2010BA: it's required when the subscriber is the patient (SBR02 = 18), for the patient's birth date and gender." |
| `SubscriberIdMissing` | 4 | `NM1`, 9 | the subscriber is a person with neither NM108 nor NM109 | 27, `2010BA`: "NM109: the member ID is missing: NM108 and NM109 are required when the subscriber is a person (NM102 = 1)." |
| `InvalidDiagnosisPointer` | 4 | `SV1`, 7 | a service line's pointer (SV107-1 to -4) names a diagnosis its claim's HI doesn't have: 0 or less, above 12, or a position with no code | 24, `2400`, claim 1000A: "SV107-2: points to diagnosis 2, which the claim doesn't have." |
| `UnknownPlaceOfServiceCode` | 5 | `CLM`, 5, or `SV1`, 5 | a claim's place of service (CLM05-1, when CLM05-2 = B) or a line's (SV105) isn't on the [place-of-service list](../src/EdiConsole/CodeSets/place-of-service.txt) | 36, `2300`, claim 1001A: "CLM05-1: 99 isn't on the place-of-service code list."; 24, `2400`, claim 1000A: "SV105: 98 isn't on the place-of-service code list." |
| `UnknownDiagnosisCode` | 5 | `HI`, 1 to 12 | a claim's ICD-10-CM diagnosis (HI01-2 when HI01-1 = ABK, or HI02-2 to HI12-2 when their qualifier is ABF) isn't on the [ICD-10-CM list](../src/EdiConsole/CodeSets/icd-10-cm.txt) | 22, `2300`, claim 1000A: "HI01-2: J0290 isn't on the ICD-10-CM code list." |
| `UnknownProcedureCode` | 5 | `SV1`, 1 | a service line's procedure code (SV101-2, when SV101-1 = HC) isn't on the [HCPCS list](../src/EdiConsole/CodeSets/hcpcs.txt) | 39, `2400`, claim 1001A: "SV101-2: 99999 isn't on the HCPCS code list." |
| `BillingProviderNpiMissing` | policy, from 3 | `NM1`, 9 | the billing provider sends neither NM108 nor NM109, while `Ingestion:RequireBillingNpi` is true (the default) | 7, `2010AA`: "NM109: the billing provider's NPI is missing: NM108 (XX) and NM109 are required." |

Worth knowing:

- **A rule doesn't repeat `IsValid`.** NM108 without NM109 is a broken pair, which `IsValid` reports on NM109
  (`ConditionalRequiredDataElementMissing`), so `SubscriberIdMissing` and `BillingProviderNpiMissing` are only for
  neither. In the same way,
  `SubscriberPatientNotPerson` is only for NM102 = 2: an empty NM102, or one off the list, is `IsValid`'s. A subscriber
  with no name loop at all is `IsValid`'s too (`RequiredSegmentMissing` with `Segment` `2010BA`): no rule reports
  inside it. And `InvalidDiagnosisPointer` judges only a pointer `IsValid` accepts, 1 or 2 digits after an optional
  minus sign: `A`, `+3` or `123` is `IsValid`'s (`InvalidCharacterInDataElement`, `DataElementTooLong`). A claim with
  no HI gets `IsValid`'s one row (`RequiredSegmentMissing` with `Segment` `HI`), not one per pointer.
  The SNIP 5 rules judge only a code of the length `IsValid` checks, and only under the qualifier `IsValid` accepts:
  a place of service longer than 2, a diagnosis longer than 30 or a procedure longer than 48 is `IsValid`'s
  (`DataElementTooLong`), and so is a qualifier off its list (`InvalidCodeValue`), such as CLM05-2 other than B.
- **Some codes aren't judged at all.** An ICD-9-CM diagnosis (BK, BF) and a procedure under SV101-1 ER, IV or WK are
  from lists we don't hold, so they pass SNIP 5 unchecked.
- **A structural error stops the rules that compare values** for that transaction (the gate): the four SNIP 4 rules
  above are of that kind, and so is the NPI policy. The SNIP 5 rules aren't: each checks one value against a list, so
  they still run.
- **Each rule runs from its SNIP level.** At the default level, 4, the four SNIP 4 rules and the NPI policy run; from
  5, the three SNIP 5 rules too; at 3, only the NPI policy; at 1–2, none. The NPI policy isn't a SNIP check, but it
  runs from 3: it leaves a half NM108/NM109 pair to `IsValid`, which checks pairs from 3. Below 3, nothing checks the
  NPI.
