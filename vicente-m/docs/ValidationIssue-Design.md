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
| `Segment` | `nvarchar(3)`, nullable | — | ● `Name` | ↓ its segment's `Name` |
| `SegmentPosition` | `int`, nullable | — | ● `Position` | ↓ its segment's `Position` |
| `LoopId` | `nvarchar(50)`, nullable | — | ● `LoopId` (`""` → null) | ↓ its segment's `LoopId` |
| `ElementPosition` | `int`, nullable | — | — | ● `Position` |
| `Code` | `nvarchar(100)`, required | ● a `MessageErrorCode` | ● a `SegmentErrorCode` | ● a `DataElementErrorCode` |
| `Message` | `nvarchar(2000)`, required | ● ours: `Transaction set 0001: …` | ● EdiFabric's (ours if blank) | ● the location + EdiFabric's: `SBR08 (data element 584): …` |
| **Rows per node** | | one per code in `Codes` | one per code in `Codes`: **none** if it has no codes | one |

● filled from this level · ↓ copied down from the parent · — null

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
├─ Validate the 837P: EdiFabricValidator
│     └─ invalid ........................................... EdiFabric's codes (§1–§4)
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
| `UnsupportedTransaction` | Parse | [`ParsedFileBuilder`](../src/EdiConsole/Parsing/ParsedFileBuilder.cs), as a [`ParseProblem`](../src/EdiConsole/Parsing/ParseProblem.cs) the facade copies | the transaction's ST02 | null | `837i-sample.edi`, ST02 `987654`: "Unsupported transaction TS837I (005010X223A2): only 837P (005010X222A1) is ingested." |
| `Unreadable` | Parse | `ParsedFileBuilder`, as a `ParseProblem` | ST02 if EdiFabric found one, else null | null | `sample_275_with_attachment.edi`, ST02 `0001`: "InvalidSpecOrAssembly: Type with attribute'[Message(X12, 005010X215, 275)]' was not found in assembly …" |
| `UnexpectedItem` | Parse | `ParsedFileBuilder`, as a `ParseProblem` | null | null | none: a safety net for any item the parser has no case for, or one with nowhere to go, such as a GE with no GS before it |
| `EmptyFile` | after Parse | `IngestionService`, when the parser found nothing at all | null | null | `TestClaimPaymentEmpty.edi`: "The file contains no transaction sets." |
| `UnmappableTransaction` | Map | `IngestionService`, when [`ClaimMapper`](../src/EdiConsole/Mapping/ClaimMapper.cs) throws `InvalidDataException` | the transaction's ST02 | null | none: a safety net for a valid 837P that lacks a value the model needs. The message names it, e.g. "2010AA NM109 (billing provider NPI) is missing." |

The `UnsupportedTransaction` and `Unreadable` examples come from a run at SNIP 1. At the default level 4, those two
files have GS08 values that aren't on HIPAA's list, so they stop at the envelope and store only envelope rows (§7).

None of these problems points at a segment or an element, so they only use the top of the row: **with ST02 they look
like transaction-level rows; without it, they point at the file as a whole.** The shape can't tell `UnsupportedTransaction`
(ours) from `SegmentsCountNotMatching` (EdiFabric's), so **`Code` is what tells the source apart**: these five codes
and the envelope's (§7) are ours, and any other code is EdiFabric's. That's why `Code` is a string and not an enum.

The full key, with the file level and the envelope added:

| `TransactionSetControlNumber` | `Segment` | `ElementPosition` | Points at | Codes |
|:-:|:-:|:-:|---|---|
| any | `ISA`, `IEA`, `GS` or `GE` | any | **the envelope** (§7) | the envelope's codes; EdiFabric's element codes |
| □ | □ | □ | **the file**: no transaction identified | `EmptyFile`, `UnexpectedItem`; `Unreadable` when no ST02 was found |
| ■ | □ | □ | **one transaction** | EdiFabric's transaction codes, `UnsupportedTransaction`, `Unreadable`, `UnmappableTransaction` |
| ■ | ■ | □ | **one segment** | EdiFabric's segment codes |
| ■ | ■ | ■ | **one element** | EdiFabric's element codes |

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

**A problem between segments** gets a code of ours
([`EnvelopeCodes`](../src/EdiConsole/Validation/Envelope/EnvelopeCodes.cs)). The examples come from edited copies of
the samples (2026-12-08) and from the tests:

| Code | `Segment`, element | When | Example message |
|---|---|---|---|
| `InterchangeHeaderMissing` | `ISA` | the reader found no ISA, so the file can't be read as X12 | a CSV: "The reader found no ISA segment, so the file can't be read as X12. Reader: ImproperEndOfFile: Reached the end of the stream but did not find a valid X12 document." |
| `InterchangeTrailerMissing` | `IEA` | an interchange has no IEA | "Interchange 000000101 has no IEA: the file may be cut off." |
| `InterchangeControlNumberMismatch` | `IEA`, 2 | IEA02 isn't the ISA13 it closes | "IEA02 000000999 doesn't match ISA13 000000905." |
| `GroupCountMismatch` | `IEA`, 1 | IEA01 isn't the number of groups | "IEA01 says 2 functional group(s); interchange 000000101 has 1." |
| `GroupTrailerMissing` | `GE` | a group has no GE | "Group 101 has no GE. Interchange 000000101." |
| `GroupControlNumberMismatch` | `GE`, 2 | GE02 isn't the GS06 it closes | "GE02 999 doesn't match GS06 101. Interchange 000000101." |
| `TransactionCountMismatch` | `GE`, 1 | GE01 isn't the number of transactions in the group | "GE01 says 2 transaction set(s); group 101 has 1. Interchange 000000101." |
| `DuplicateMessageControlNumber` | `GS`, with the repeated ST02 | two transactions in one group share an ST02. EdiFabric's own name for it, from its error codes | "ST02 1239 appears 2 times in group 101. Interchange 000000101." |
| `ImplementationReferenceMismatch` | `GS`, 8, with that transaction's ST02 | from SNIP 2: a transaction's ST03 names another guide than its group's GS08 | "ST03 005010X222A1 of transaction set 0001 doesn't match GS08 005010X223A2 of group 101. Interchange 000000101." |

The reader's problems outside any transaction, such as `Unreadable` for "GS was not found.", count as envelope issues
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
