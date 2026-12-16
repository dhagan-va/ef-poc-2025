# Phase 3: SNIP validation plan

**Reference guide:** [Meritain Health, 837 Professional Companion Guide, v2.0](https://meritain.com/wp-content/uploads/2024/09/837-5010-IB-Professional-Health-Care-Claim-Companion-Guide.pdf).
It lists the 837P's fields with their usage (required, situational, not used) and the values the partner accepts. We
use it in two ways:

- as a free stand-in for HIPAA's own guide (X12's TR3 005010X222A1, which X12 sells);
- as a real partner's rules (SNIP 7).

## Who checks what

| SNIP | What | Checked by | Example from the guide |
|---|---|---|---|
| 1 | X12 syntax; envelope trailers against headers | EdiFabric (reader, `IsValid`); our envelope comparisons | IEA02 = ISA13; GE01 = number of transactions |
| 2 | HIPAA's values, lengths and usage | EdiFabric `IsValid`; for the envelope, `ISA/GS.Validate()` with HIPAA's code lists | ISA12 `00501`, GS08 `005010X222A1` |
| 3 | Balancing | EdiFabric (a rule in its template) | CLM02 = sum of SV102 |
| 4 | Rules between segments | our rules, after `IsValid` | SBR02 `18` → subscriber NM102 `1` |
| 5 | External code sets | our rules, after `IsValid`, with CMS lists | place of service (CLM05-1, SV105), ICD-10-CM (HI), HCPCS (SV101-2): the guide gives no list for them |
| 6 | Service-type rules | not planned yet | — |
| 7 | Partner rules | the envelope: `ISA/GS.Validate()` with the partner's lists, and our rule for ISA07; the transaction: our rules, after `IsValid` | ISA01 and ISA03 `00`, ISA07 `30`, ISA11 `^`, ISA16 `:`, the partner's receiver ID in ISA08 and GS03 |

`Ingestion:SnipLevel` goes from 1–4 to 1–7. EdiFabric runs at `min(level, 4)` with no code lists of ours, and each of
our checks runs once the level reaches its own. Keeping SNIP 5–7 out of `IsValid` means that a 999 built from it, if
we ever send one, carries SNIP 1–4 only; claim-level findings belong in a 277.

## The flow and our rules

```
For each file
 ├─ A. Envelope, once per file (step 1)
 │     ├─ EdiFabric's reader reads the whole file; its ISA, GS, GE and IEA are kept
 │     ├─ ISA.Validate() / GS.Validate() with HIPAA's lists, plus the partner's envelope values
 │     └─ envelope rules: trailers and counts · ST02 unique in its group · ST03 = GS08
 │     a bad envelope stops the file here by default (StopOnEnvelopeIssues = true)
 │
 └─ B. Transaction, once per transaction
       ├─ 1. IsValid at min(level, 4)     ST…SE only: EdiFabric's SNIP 1–4, no lists of ours
       │     the segments it reports missing are kept as labels such as "2300 HI" (ReportedMissing)
       ├─ 2. gate: a structural error, other than a missing segment?   yes → skip the rules that compare values
       └─ 3. one walk through the transaction, running each rule at its level (below)
             first, each segment gets the position IsValid would give it (SegmentIndex)
```

### The walk

The validator walks each transaction once, with nested loops that follow the 837P. At each level it builds a
**scope**: the loop it's in, plus a link to the level above (`Parent`). Then it runs the rules registered for that
scope:

```
the transaction                      → TransactionScope: no rule planned yet
 └─ each billing provider (2000A)    → BillingProviderScope: billing NPI required (policy, from SNIP 3)
     └─ each subscriber (2000B)      → SubscriberScope: SBR02 18 → NM102 1 and DMG · NM102 1 → NM109
         └─ each claim (2300)        → ClaimScope: place of service (CLM05-1) · ICD-10-CM (HI)
             └─ each line (2400)     → ServiceLineScope: SV107 → HI · place of service (SV105) · HCPCS (SV101-2)
```

- **Rules never loop over the transaction.** A rule gets one scope, and climbs up through `Parent` when it needs a
  higher level: the SV107 rule reads its claim's HI that way.
- **Claims sit in two places:** under the subscriber, or under a dependent (2000C). The walk visits both, the
  subscriber's own claims first, as in the file, so no rule has to remember.
- **The level and the gate are checked once per transaction**, before the walk, for each scope's rules.
- **A partner's list runs at the level of its element**, for example SBR09 at the subscriber.

In code, the walk is one class, written once:
[`TransactionWalk`](../src/EdiConsole/Validation/Transactions/TransactionWalk.cs). Each list of rules comes from DI; the
scopes are described under "A rule" below.
[`TransactionValidator`](../src/EdiConsole/Validation/Transactions/TransactionValidator.cs) runs `IsValid`, then builds
the scope the walk starts from, once per transaction.

The envelope works the same way, with two scopes: the interchange (ISA…IEA) and each group (GS…GE).

### A rule

A rule implements [`IValidationRule<TScope>`](../src/EdiConsole/Validation/IValidationRule.cs): the SNIP level from
which it runs (1–7; for a policy rule, the level from which `IsValid` checks what the rule leaves to it, or null to run
at every level), whether the gate skips it (`SkipOnStructuralError`: true unless it checks one value against a list),
and `Check(scope)`.

The scopes are records, one per level, in [Validation/Transactions](../src/EdiConsole/Validation/Transactions/). Each
holds the loop at its level (`Loop`), its parent, and shortcuts to the levels above (`scope.Claim`,
`scope.Subscriber`, `scope.Transaction`). `TransactionScope` also holds the envelope's ISA and GS, the segments
`IsValid` reported missing (`ReportedMissing`, as labels such as "2300 HI") and the transaction's `SegmentIndex`
(`Segments`). A claim's scope, and its lines', give the claim's CLM01 to the issue helpers.

A simple rule, from step 3:
[`SubscriberIdRequiredRule`](../src/EdiConsole/Validation/Transactions/SubscriberIdRequiredRule.cs). It has no loop: it
checks the one subscriber it's given. Its `scope.Issue(nm1, 9, …)` points the issue at that NM1's 9th element the way
`IsValid` points its errors: the segment, its position and its loop. See "Where an issue points" below.

**How a rule reaches other data.** Data from the file starts at the rule's scope; everything else comes through its
constructor:

| A rule needs | It uses | Example |
|---|---|---|
| Its own level | `scope.Loop` | the subscriber rule above reads its NM1 |
| Something inside its level | `scope.Loop`, going down | a claim rule reads its lines, when the check is about the claim as a whole |
| A level above | the shortcuts `scope.Claim`, `scope.Subscriber`, `scope.Transaction` (built on `Parent`) | the SV107 rule below reads its claim's HI |
| Whether `IsValid` reported a segment missing | `scope.Transaction.ReportedMissing` | the SV107 rule below, on a claim with no HI |
| The envelope (sender, version) | `scope.Transaction.Isa` and `.Gs` | a partner rule checks who sent the file |
| A sibling, such as another claim | nothing: the rule belongs one level up, where it can loop | "CLM01 unique in a transaction" would be a transaction rule |
| Code lists, partner settings, history | its constructor (DI) | `PlaceOfServiceRule(ICodeSets codeSets)`; the partner's ISA07 list, through `IOptions<PartnerOptions>` |

**Rule of thumb:** if a rule keeps reaching sideways, it sits at the wrong level; move it up one scope.

Context that isn't a level of its own, such as the dependent (2000C) a claim is for, is passed in by the walk:
`ClaimScope.Patient`.

A rule that climbs, also from step 3:
[`DiagnosisPointerRule`](../src/EdiConsole/Validation/Transactions/DiagnosisPointerRule.cs). It runs once per service
line, and reads its claim's diagnoses through `scope.Claim`. When the claim has no HI, it looks for "2300 HI" in
`scope.Transaction.ReportedMissing`.

**When a segment a rule reads is missing**, the rule does one of three things:

| The missing segment is… | The rule… | Example |
|---|---|---|
| what the rule requires | reports it: that's its finding | "SBR02 `18` → subscriber DMG present" |
| what the rule needs to decide | returns no issues: nothing to judge | the subscriber rule above, with no NM1 (so no NM102) |
| what the rule compares against | skips its findings if `IsValid` reported the segment, and reports them otherwise | the SV107 rule above, on a claim with no HI |

The third case looks the segment up in `scope.Transaction.ReportedMissing`, so a missing segment is never silent: if
`IsValid` didn't report it (at SNIP 1 it reports none), the rule reports what it finds. The set is built once per
transaction, right after `IsValid`, in [`EdiFabricValidator`](../src/EdiConsole/Validation/EdiFabricValidator.cs). Each
label names the loop, then what's missing in it:

| `IsValid` reports missing | Label | Example |
|---|---|---|
| a segment | its loop, then the segment | "2300 HI": a claim's diagnoses |
| a whole loop | its parent loop, then the loop's ID: its segments aren't listed | "2000B 2010BA": the subscriber's name loop |
| anything outside a loop | the name alone | "BHT", "1000A" |

So a rule that looks up a segment also looks up its loop: a subscriber with no 2010BA gives "2000B 2010BA", never
"2010BA NM1".

The labels are per transaction, not per claim, because `IsValid`'s errors give the loop and a position, not the claim.
That's enough: `IsValid` reports each missing segment once (see
[MissingSegmentTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/MissingSegmentTests.cs)).

The type a rule implements decides where it runs. Registering it in DI takes one line:

```csharp
services.AddSingleton<IValidationRule<SubscriberScope>, SubscriberIdRequiredRule>();   // once per subscriber
services.AddSingleton<IValidationRule<ServiceLineScope>, DiagnosisPointerRule>();      // once per service line
```

A rule that checks one value against a list differs in two ways: it sets `SkipOnStructuralError => false`, and it gets
its list through its constructor (for example, CMS's place-of-service codes). Place of service is checked at two
levels, so its rule implements both `IValidationRule<ClaimScope>` and `IValidationRule<ServiceLineScope>`.

### Where an issue points

An issue points at its segment the way `IsValid` points at its errors: the segment's ID, its position in the
transaction (ST is 1), its loop and the element. It also names what it's about: the transaction (ST02) and, in a claim
or one of its lines, the claim (CLM01). A rule passes the segment object, and a helper in
[`ScopeIssues`](../src/EdiConsole/Validation/Transactions/ScopeIssues.cs) fills in the rest:

- `scope.Issue(segment, element, …)`, for a segment that is there: its ID, position and loop come from the index.
- `scope.Missing(segmentId, loopId, after, …)`, for a segment that isn't: the position right after the segment it
  follows, as `IsValid` gives a missing segment (a claim's HI at 22 when its CLM is at 21). A test checks these
  positions against the ones `IsValid` reports.

For example, the SV107 rule's issue reads "SV107-2: points to diagnosis 3, which the claim doesn't have.", with the
claim's CLM01, the SV1's position and loop `2400`. The DMG rule uses `Missing`, with the subscriber's last segment
before DMG (N4, N3 or NM1) as `after`. As in EdiFabric's rows, the component goes in the message
([ValidationIssue-Design](ValidationIssue-Design.md)).

The positions come from a `SegmentIndex`, built once per transaction before the walk. It counts the tree's segments
in template order, which is how `IsValid` numbers its errors. The code:
[`SegmentIndex`](../src/EdiConsole/Validation/Transactions/SegmentIndex.cs).

On a file in the guide's order, these positions are the file's. Two cases shift them, for EdiFabric's rows and ours
alike:

- an `All` group sent in another order than the template's, which EdiFabric accepts: segments or loops that share an
  ID, such as a claim's REF segments, or the subscriber's and the payer's NM1 loops;
- the segments after one the reader dropped.

We keep EdiFabric's count, so all the rows of a transaction use one numbering.
[Segment-Positions.md](Segment-Positions.md) explains the count, with examples of both cases.

## Our rules

Every rule we plan, in one place. "On a structural error" says what the gate does to a transaction rule when `IsValid`
finds one (other than a missing segment): rules that compare values are skipped, rules that check one value against a
list still run. Envelope rules (—) run before `IsValid`, so the gate doesn't apply to them.

| Rule | SNIP | Scope | On a structural error | Step |
|---|---|---|---|---|
| IEA02 = ISA13 | 1 | interchange | — | 1 |
| IEA01 = the number of groups | 1 | interchange | — | 1 |
| IEA present | 1 | interchange | — | 1 |
| GE02 = GS06 | 1 | group | — | 1 |
| GE01 = the number of transactions | 1 | group | — | 1 |
| GE present | 1 | group | — | 1 |
| ST02 unique in its group | 1 | group | — | 1 |
| ST03 = GS08 | 2 | group | — | 1 |
| SBR02 `18` → subscriber NM102 `1` | 4 | subscriber | skipped | 3 |
| SBR02 `18` → subscriber DMG present | 4 | subscriber | skipped | 3 |
| Subscriber NM102 `1` → NM109 present | 4 | subscriber | skipped | 3 |
| Every SV107 pointer → an HI code the claim has | 4 | service line | skipped | 3 |
| Place of service on CMS's list (CLM05-1, SV105) | 5 | claim and service line | runs | 4 |
| Diagnosis on the ICD-10-CM list (HI) | 5 | claim | runs | 4 |
| Procedure on the HCPCS list (SV101-2) | 5 | service line | runs | 4 |
| ISA07 on the partner's list | 7 | interchange | — | 5 |
| A value on a list the partner narrows | 7 | the level of its element | runs | 5 |
| Billing NPI present | policy, from 3 | billing provider | skipped | 5 |

## Steps

Each step is exercised against the samples and comes with its tests and docs. The rules each step builds are listed
in "Our rules".

1. **Envelope**, read with EdiFabric's reader: the parser passes its ISA, GS, GE and IEA through (today it ignores GS,
   GE and IEA), and the envelope is judged before any `IsValid`.
   - First, check how the reader reports a file that isn't X12 at all: it must still become `InterchangeHeaderMissing`.
   - `ISA/GS.Validate()` with HIPAA's code lists.
   - Our comparisons: the trailers and counts, ST02 unique in its group, ST03 = GS08.
   - `Ingestion:StopOnEnvelopeIssues` (default `true`).
2. **Rule mechanism:** the scopes, the walk and `IValidationRule<TScope>`, as in "The flow and our rules". Every rule of
   ours uses it: the envelope's comparisons, SNIP 4, 5 and 7, and policy.
   - `EdiFabricValidator` catches an exception from `IsValid` and turns it into one issue (see "Decided").
   - `TransactionScope.ReportedMissing`, built from `IsValid`'s result (see "A rule").
   - `SegmentIndex` and the `Issue` helpers (see "Where an issue points"). A test checks that the index gives the
     positions `IsValid` reports.
   - `ValidationIssue.PatientControlNumber` (CLM01, as on `Claim`): one migration, and the column in
     [ValidationIssue-Design.md](ValidationIssue-Design.md).
3. **SNIP 4 rules.**
   - SBR02 = `18` requires subscriber NM102 = `1`, and the subscriber's DMG.
   - Subscriber NM102 = `1` requires NM109.
   - Every SV107 pointer refers to an existing HI code.

   `BillingProvider.Npi` and `Subscriber.MemberId` become optional, and the mapper keeps SV101-1.
4. **SNIP 5 rules**, after `IsValid`: place of service (CLM05-1, SV105), ICD-10-CM (HI) and HCPCS (SV101-2), checked
   against code lists read once per run. Active from level 5.
   - The lists are text files in the repo, in [src/EdiConsole/CodeSets](../src/EdiConsole/CodeSets), one code per
     line. Each holds only the codes the samples use, checked against its source, which the file names: for example,
     place-of-service.txt holds 11 and 19, from CMS's Place of Service Code Set.
   - A sample code that its source doesn't have stays off the list, so the rule reports it: J0290 and R0510, in
     `837-sample-file-unexpected-segment.edi`, aren't ICD-10-CM codes.
   - Diagnoses are judged only when they're ICD-10-CM (ABK in HI01, ABF in HI02 to HI12): ICD-9-CM codes (BK, BF) pass
     unchecked. Procedures are judged only when SV101-1 = HC.
   - The HCPCS list is taken from CMS's Physician Fee Schedule file, which lists CPT codes. It holds the codes only:
     CPT's descriptions are the AMA's copyright.
5. **SNIP 7: a partner profile** in configuration, one for the app (see "Decided").
   - Its envelope values, in `Partner:Envelope` by element, through `ISA/GS.Validate()` (step 1), from SNIP 7. ISA07 is
     the exception: EdiFabric gives it the same list as ISA05, so a rule of ours checks it, with the same code and
     message. The profile can list only the elements it can narrow; any other stops the run at startup.
   - Any list it narrows inside the transaction, as our rules after `IsValid`.
   - "Billing NPI required", as a policy rule: a billing provider must send its NPI (2010AA NM108 `XX` and NM109),
     unless `Ingestion:RequireBillingNpi` is false; it's true by default. The rule reports only a billing provider
     with neither: one without the other is a broken pair, which `IsValid` reports from SNIP 3. So the rule runs from
     SNIP 3 too; below it, nothing checks the NPI.
6. **README:** the new settings. New log events also go in [log-events.md](log-events.md).

## Decided

- The envelope is checked first. By default, a bad envelope stops the file before its transactions are validated.
- A file is accepted or rejected as a whole. (Meritain rejects per transaction; we keep per file.)
- Envelope issues use the existing issue columns.
- SNIP 5 and 7 run as our rules after `IsValid`, not inside it through EdiFabric's code-list maps: a 999 should carry
  SNIP 1–4 only, and whatever runs inside `IsValid` would end up in one.
- One partner profile: the app ingests for one receiver, the reference guide's, from any number of submitters. The
  profile holds the receiver's values and none of the sender's (ISA05, ISA06, GS02), so at SNIP 7 a file addressed to
  another receiver is rejected: `837p-sample.edi`, sent to ISA08 `11111`, gets rows for ISA07, ISA08 and GS03.
- The envelope is read with EdiFabric's reader. It returns every envelope segment, broken or not, so all our envelope
  checks work on its output.
- The gate: when `IsValid` finds a structural error other than a missing segment, our rules that compare values
  (SNIP 4, policy) are skipped for the whole transaction. For example, if a claim's CLM segment is missing, EdiFabric
  puts that claim's service lines under the previous claim, and a rule would check them against the wrong claim.
- A missing segment alone doesn't close the gate. A rule then skips the findings the missing segment causes, but only
  when `IsValid` has reported that segment, which the rule checks in `TransactionScope.ReportedMissing`; otherwise it
  reports them. For example, if a claim's HI is missing, `IsValid` reports it once, the SV107 pointer rule skips that
  claim's lines, and every other claim is still checked.
- `ReportedMissing` holds labels such as "2300 HI", per transaction: `IsValid`'s errors name the loop, not the claim,
  and it reports each missing segment once, from SNIP 2; a whole loop missing is one label, its ID ("2000B 2010BA") (see
  [MissingSegmentTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/MissingSegmentTests.cs)).
- A rule with nothing to judge returns no issues: with no NM1 there's no NM102, so the subscriber ID rule says nothing.
- A rule that requires a segment reports it missing: "SBR02 `18` → subscriber DMG present" does. (`IsValid` never
  reports a missing situational segment.)
- A rule doesn't report what `IsValid` reports on the same element: NM108 without NM109 is a broken pair, which
  `IsValid` reports on NM109, so the member ID rule reports only a person with neither.
- Each condition in a rule says what it leaves to `IsValid` and names the test that shows it, which runs the app's
  validator with a row for each case (the form is in
  [IValidationRule.Check](../src/EdiConsole/Validation/IValidationRule.cs)). For example, the member ID rule's finding
  lists the broken pair as `IsValid`'s, and its test has that row.
- If `IsValid` throws, the transaction is rejected with one issue, and our rules don't run on it. (At SNIP 3 and 4
  it throws on a claim left with no service lines; see
  [IsValidThrowsTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/IsValidThrowsTests.cs).)
- Rules that check one value against a list (SNIP 5, a partner's lists) aren't gated: a code is right or wrong
  whatever else is broken.
- Each rule declares its scope: the level it checks, such as a subscriber or a claim. One walk per transaction runs
  every rule at its level, so no rule loops over the transaction.
- An issue points at its segment as `IsValid` does: the ID, the position (ST = 1), the loop and the element, from
  `SegmentIndex`. A rule passes the segment object, not its name: the SV107 rule passes its line's SV1, and the
  pointer's component (`SV107-2`).
- Positions follow EdiFabric's count, the tree in template order, so all the rows of a transaction use one numbering
  ([why](Segment-Positions.md#43-why-edifabrics-way)).
- Every issue from a claim or a service line names its claim (CLM01), in `ValidationIssue.PatientControlNumber`.

## Deferred

- A gate per subscriber, so that one damaged subscriber doesn't hide the rules of the others. `SegmentIndex` gives
  the positions to map `IsValid`'s errors to subscribers. A gate per claim isn't enough: a missing HL moves a claim
  under the previous subscriber.
- Fingerprinting whole transactions, to catch the same content re-sent under new control numbers.
- CLM01 on EdiFabric's own rows too, found from each error's position with `SegmentIndex`.
- Positions that follow the file where EdiFabric's don't: an `All` group in another order, and the segments after a
  dropped one.
- A duplicate-claim rule (CLM01 + billing NPI, except replacements and voids). No partner guide asks for it, and
  CLM01, Meritain's "Patient Account Number", may repeat across a patient's visits, so the key needs more design.

## Notes on the guide

- ISA08 says `161264154` and GS03 says `161216454`. They may differ on purpose, or one may be a typo: confirm both
  with Meritain. `appsettings.json` has both as printed.
- Meritain sends 999 acknowledgments, and 277CA ones on request. We don't produce acknowledgments in this phase.
