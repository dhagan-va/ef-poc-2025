# Phase 3: SNIP validation plan

**Reference guide:** [Meritain Health, 837 Professional Companion Guide, v2.0](https://meritain.com/wp-content/uploads/2024/09/837-5010-IB-Professional-Health-Care-Claim-Companion-Guide.pdf).
It lists the 837P's fields with their usage (required, situational, not used) and the values Meritain accepts. We use
it in two ways:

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
| 7 | Partner rules | the envelope: `ISA/GS.Validate()` with the partner's lists; the transaction: our rules, after `IsValid` | ISA01 `00`, ISA07 `30`, ISA11 `^`, ISA16 `:`, Meritain's receiver ID in ISA08 and GS03 |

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
 └─ each billing provider (2000A)    → BillingProviderScope: billing NPI required (policy)
     └─ each subscriber (2000B)      → SubscriberScope: SBR02 18 → NM102 1 and DMG · NM102 1 → NM109
         └─ each claim (2300)        → ClaimScope: place of service (CLM05-1) · ICD-10-CM (HI)
             └─ each line (2400)     → ServiceLineScope: SV107 → HI · place of service (SV105) · HCPCS (SV101-2)
```

- **Rules never loop over the transaction.** A rule gets one scope, and climbs up through `Parent` when it needs a
  higher level: the SV107 rule reads its claim's HI that way.
- **Claims sit in two places:** under the subscriber, or under a dependent (2000C). The walk visits both, so no rule
  has to remember.
- **The level and the gate are checked once per transaction**, before the walk, for each scope's rules.
- **A partner's list runs at the level of its element**, for example SBR09 at the subscriber.

In code, the walk is one class, written once. Each list of rules comes from DI; the scopes are defined under "A rule"
below. The validator builds the scope the walk starts from, once per transaction:

```csharp
var scope = new TransactionScope(transaction, isa, gs, ReportedMissing(result), new SegmentIndex(transaction));
```

```csharp
public sealed class TransactionWalk(
    IEnumerable<IValidationRule<TransactionScope>> transactionRules,
    IEnumerable<IValidationRule<BillingProviderScope>> billingProviderRules,
    IEnumerable<IValidationRule<SubscriberScope>> subscriberRules,
    IEnumerable<IValidationRule<ClaimScope>> claimRules,
    IEnumerable<IValidationRule<ServiceLineScope>> serviceLineRules)
{
    public List<ValidationIssue> Run(TransactionScope transaction, byte level, bool structuralError)
    {
        var issues = new List<ValidationIssue>();
        var forTransaction = Active(transactionRules);            // level and gate: checked once per transaction
        var forBillingProvider = Active(billingProviderRules);
        var forSubscriber = Active(subscriberRules);
        var forClaim = Active(claimRules);
        var forServiceLine = Active(serviceLineRules);

        RunAll(forTransaction, transaction);
        foreach (var loop2000A in transaction.Loop.Loop2000A ?? [])     // a damaged tree can lack any loop
        {
            var billingProvider = new BillingProviderScope(transaction, loop2000A);
            RunAll(forBillingProvider, billingProvider);
            foreach (var loop2000B in loop2000A.Loop2000B ?? [])
            {
                var subscriber = new SubscriberScope(billingProvider, loop2000B);
                RunAll(forSubscriber, subscriber);
                foreach (var claim in ClaimsOf(subscriber))
                {
                    RunAll(forClaim, claim);
                    foreach (var loop2400 in claim.Loop.Loop2400 ?? [])
                        RunAll(forServiceLine, new ServiceLineScope(claim, loop2400));
                }
            }
        }
        return issues;

        IValidationRule<T>[] Active<T>(IEnumerable<IValidationRule<T>> rules) => rules
            .Where(r => r.SnipLevel is null || r.SnipLevel <= level)             // its SNIP level applies
            .Where(r => !(structuralError && r.SkipOnStructuralError))            // and the gate lets it through
            .ToArray();

        void RunAll<T>(IValidationRule<T>[] rules, T scope)
        {
            foreach (var rule in rules)
                issues.AddRange(rule.Check(scope));
        }
    }

    // Claims sit under the subscriber (2000B) or under one of its dependents (2000C).
    private static IEnumerable<ClaimScope> ClaimsOf(SubscriberScope subscriber)
    {
        foreach (var loop2300 in subscriber.Loop.Loop2300 ?? [])
            yield return new ClaimScope(subscriber, null, loop2300);
        foreach (var loop2000C in subscriber.Loop.Loop2000C ?? [])
            foreach (var loop2300 in loop2000C.Loop2300 ?? [])
                yield return new ClaimScope(subscriber, loop2000C, loop2300);
    }
}
```

The envelope works the same way, with two scopes: the interchange (ISA…IEA) and each group (GS…GE).

### A rule

```csharp
public interface IValidationRule<in TScope>
{
    byte? SnipLevel { get; }                       // 1–7; null = policy, which runs at every level
    bool SkipOnStructuralError => true;            // the gate; false for one value against a list
    IEnumerable<ValidationIssue> Check(TScope scope);
}

// What every scope gives the Issue helper ("Where an issue points"): its transaction, and its claim, if it's in one.
public interface IScope
{
    TransactionScope Transaction { get; }
    string? ClaimId => null;                       // CLM01
}

// One scope per level: the object at that level (Loop), its parent, and shortcuts to the levels above.
// ReportedMissing: the segments IsValid reported missing in this transaction, as labels such as "2300 HI".
// Segments: every segment of the transaction, numbered as IsValid numbers them.
public sealed record TransactionScope(TS837P Loop, ISA Isa, GS Gs, IReadOnlySet<string> ReportedMissing,
    SegmentIndex Segments) : IScope
{
    public TransactionScope Transaction => this;
}
public sealed record BillingProviderScope(TransactionScope Parent, Loop_2000A_837P Loop) : IScope
{
    public TransactionScope Transaction => Parent;
}
public sealed record SubscriberScope(BillingProviderScope Parent, Loop_2000B_837P Loop) : IScope
{
    public TransactionScope Transaction => Parent.Transaction;
}
// Patient: the dependent (2000C) the claim is for; null when the subscriber is the patient.
public sealed record ClaimScope(SubscriberScope Parent, Loop_2000C_837P? Patient, Loop_2300_837P Loop) : IScope
{
    public SubscriberScope Subscriber => Parent;
    public TransactionScope Transaction => Parent.Transaction;
    public string? ClaimId => Loop.CLM_ClaimInformation?.PatientControlNumber_01;
}
public sealed record ServiceLineScope(ClaimScope Parent, Loop_2400_837P Loop) : IScope
{
    public ClaimScope Claim => Parent;
    public SubscriberScope Subscriber => Parent.Subscriber;
    public TransactionScope Transaction => Parent.Transaction;
    public string? ClaimId => Parent.ClaimId;
}
```

A simple rule, from step 3. It has no loop: it checks the one subscriber it's given.

```csharp
// SNIP 4: a subscriber who is a person (NM102 = 1) needs a member ID (NM109).
public sealed class SubscriberIdRequiredRule : IValidationRule<SubscriberScope>
{
    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(SubscriberScope scope)
    {
        if (scope.Loop.AllNM1?.Loop2010BA?.NM1_SubscriberName is not { } nm1)
            yield break;                                          // no NM1, so no NM102: nothing to judge
        if (nm1.EntityTypeQualifier_02 == "1" && string.IsNullOrEmpty(nm1.ResponseContactIdentifier_09))
            yield return scope.Issue(nm1, 9, "SubscriberIdMissing",
                "the member ID is required when NM102 = 1 (a person).");
    }
}
```

`scope.Issue(nm1, 9, …)` points the issue at that NM1's 9th element the way `IsValid` points its errors: the segment,
its position and its loop. See "Where an issue points" below.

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
| Code lists, partner settings, history | its constructor (DI) | `PlaceOfServiceRule(ICodeSets codeSets)` |

**Rule of thumb:** if a rule keeps reaching sideways, it sits at the wrong level; move it up one scope.

Context that isn't a level of its own, such as the dependent (2000C) a claim is for, is passed in by the walk:
`ClaimScope.Patient`.

A rule that climbs, also from step 3. It runs once per service line, and reads its claim's diagnoses through
`scope.Claim`:

```csharp
// SNIP 4: every SV107 pointer must refer to a diagnosis the claim has (HI01–HI12).
public sealed class DiagnosisPointerRule : IValidationRule<ServiceLineScope>
{
    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(ServiceLineScope scope)
    {
        if (scope.Loop.SV1_ProfessionalService is not { CompositeDiagnosisCodePointer_07: { } sv107 } sv1)
            yield break;                                          // no pointers: nothing to judge

        var hi = scope.Claim.Loop.AllHI?.HI_HealthCareDiagnosisCode;                    // up: the claim's HI
        if (hi is null && scope.Transaction.ReportedMissing.Contains("2300 HI"))
            yield break;                                          // IsValid has reported the missing HI

        C022?[] diagnoses = new C022?[12];                        // no HI: the claim has no diagnosis
        if (hi is not null)
            diagnoses =
            [
                hi.HealthCareCodeInformation_01, hi.HealthCareCodeInformation_02, hi.HealthCareCodeInformation_03,
                hi.HealthCareCodeInformation_04, hi.HealthCareCodeInformation_05, hi.HealthCareCodeInformation_06,
                hi.HealthCareCodeInformation_07, hi.HealthCareCodeInformation_08, hi.HealthCareCodeInformation_09,
                hi.HealthCareCodeInformation_10, hi.HealthCareCodeInformation_11, hi.HealthCareCodeInformation_12,
            ];
        string?[] pointers =
        [
            sv107.DiagnosisCodePointer_01, sv107.DiagnosisCodePointer_02,
            sv107.DiagnosisCodePointer_03, sv107.DiagnosisCodePointer_04,
        ];

        for (var i = 0; i < pointers.Length; i++)                 // a non-number is EdiFabric's to report
            if (byte.TryParse(pointers[i], out var n) && (n is < 1 or > 12 || diagnoses[n - 1] is null))
                yield return scope.Issue(sv1, 7, "InvalidDiagnosisPointer",
                    $"points to diagnosis {n}, which the claim doesn't have.", component: i + 1);
    }
}
```

**When a segment a rule reads is missing**, the rule does one of three things:

| The missing segment is… | The rule… | Example |
|---|---|---|
| what the rule requires | reports it: that's its finding | "SBR02 `18` → subscriber DMG present" |
| what the rule needs to decide | returns no issues: nothing to judge | the subscriber rule above, with no NM1 (so no NM102) |
| what the rule compares against | skips its findings if `IsValid` reported the segment, and reports them otherwise | the SV107 rule above, on a claim with no HI |

The third case looks the segment up in `scope.Transaction.ReportedMissing`, so a missing segment is never silent: if
`IsValid` didn't report it (at SNIP 1 it reports none), the rule reports what it finds. The set is built once per
transaction, right after `IsValid`:

```csharp
// In the validator: the segments IsValid reported missing, as labels such as "2300 HI".
private static IReadOnlySet<string> ReportedMissing(MessageErrorContext? result) =>
    (result?.Errors ?? [])
        .Where(e => e.Codes.Contains(SegmentErrorCode.RequiredSegmentMissing))   // only the "missing" errors
        .Select(e => $"{e.LoopId} {e.Name}")                                       // the loop and the segment
        .ToHashSet();
```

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
or one of its lines, the claim (CLM01). A rule passes the segment object, and the helper fills in the rest:

```csharp
public static class ScopeIssues
{
    // A segment that is there: its ID, position and loop come from the index, e.g. "SV107-2" in claim "1000A".
    public static ValidationIssue Issue(this IScope scope, object segment, int element, string code, string message,
        int component = 0)
    {
        var (id, position, loop) = scope.Transaction.Segments[segment];
        var location = component > 0 ? $"{id}{element:00}-{component}" : $"{id}{element:00}";
        return new ValidationIssue
        {
            TransactionSetControlNumber = scope.Transaction.Loop.ST.TransactionSetControlNumber_02,
            ClaimId = scope.ClaimId,
            Segment = id,
            SegmentPosition = position,
            LoopId = loop.Length > 0 ? loop : null,
            ElementPosition = element,
            Code = code,
            Message = $"{location}: {message}",
        };
    }

    // A segment that isn't there: the position right after the one it follows, as IsValid gives a missing segment
    // (a claim's HI at 22 when its CLM is at 21).
    public static ValidationIssue Missing(this IScope scope, string segmentId, string loopId, object after,
        string code, string message) => new()
    {
        TransactionSetControlNumber = scope.Transaction.Loop.ST.TransactionSetControlNumber_02,
        ClaimId = scope.ClaimId,
        Segment = segmentId,
        SegmentPosition = scope.Transaction.Segments[after].Position + 1,
        LoopId = loopId,
        Code = code,
        Message = message,
    };
}
```

For example, the SV107 rule's issue reads "SV107-2: points to diagnosis 3, which the claim doesn't have.", with the
claim's CLM01, the SV1's position and loop `2400`. The DMG rule uses `Missing`, with the subscriber's last segment
before DMG (N4, N3 or NM1) as `after`. As in EdiFabric's rows, the component goes in the message
([ValidationIssue-Design](ValidationIssue-Design.md)).

The positions come from a `SegmentIndex`, built once per transaction before the walk. It counts the tree's segments
in template order, which is how `IsValid` numbers its errors:

```csharp
// Every segment of a transaction, numbered from ST = 1 in template order, with its ID and loop. It's the count
// IsValid uses for its errors, so our positions and EdiFabric's agree. Built once per transaction, before the walk.
public sealed class SegmentIndex
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertiesByType = new();
    private readonly Dictionary<object, (string Id, int Position, string Loop)> _segments =
        new(ReferenceEqualityComparer.Instance);

    public SegmentIndex(TS837P transaction) => Visit(transaction, loop: "");

    public (string Id, int Position, string Loop) this[object segment] => _segments[segment];

    private void Visit(object node, string loop)
    {
        var type = node.GetType();
        var segment = type.GetCustomAttributesData().FirstOrDefault(a => a.AttributeType == typeof(SegmentAttribute));
        if (segment is not null)                                          // a segment: number it
        {
            var id = segment.ConstructorArguments.FirstOrDefault().Value as string ?? type.Name;   // "NM1"
            _segments[node] = (id, _segments.Count + 1, loop);
            return;
        }
        if (type.Name.StartsWith("Loop_"))
            loop = type.Name.Split('_')[1];                               // Loop_2010BA_837P -> "2010BA"
        foreach (var property in PropertiesByType.GetOrAdd(type, InTemplateOrder))
            switch (property.GetValue(node))                              // a loop, an All group or the transaction
            {
                case IList list:
                    foreach (var item in list)
                        if (item is not null) Visit(item, loop);
                    break;
                case { } child:
                    Visit(child, loop);
                    break;
            }
    }

    // A type's [Pos] properties, in order.
    private static PropertyInfo[] InTemplateOrder(Type type) => type.GetProperties()
        .Where(p => p.GetCustomAttribute<PosAttribute>() is not null)
        .OrderBy(p => p.GetCustomAttribute<PosAttribute>()!.Pos)
        .ToArray();
}
```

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
| A value on a list Meritain narrows | 7 | the level of its element | runs | 5 |
| Billing NPI present | policy | billing provider | skipped | 5 |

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
   - `ValidationIssue.ClaimId` (CLM01): one migration, and the column in
     [ValidationIssue-Design.md](ValidationIssue-Design.md).
3. **SNIP 4 rules.**
   - SBR02 = `18` requires subscriber NM102 = `1`, and the subscriber's DMG.
   - Subscriber NM102 = `1` requires NM109.
   - Every SV107 pointer refers to an existing HI code.

   `BillingProvider.Npi` and `Subscriber.MemberId` become optional, and the mapper keeps SV101-1.
4. **SNIP 5 rules**, after `IsValid`: place of service (CLM05-1, SV105), ICD-10-CM (HI) and HCPCS (SV101-2), checked
   against CMS lists loaded at startup. Active from level 5.
5. **SNIP 7: a Meritain profile** in configuration.
   - Its envelope values, through `ISA/GS.Validate()` (step 1).
   - Any list it narrows inside the transaction, as our rules after `IsValid`.
   - "Billing NPI required", as a policy rule.
6. **README:** the new settings. New log events also go in [log-events.md](log-events.md).

## Decided

- The envelope is checked first. By default, a bad envelope stops the file before its transactions are validated.
- A file is accepted or rejected as a whole. (Meritain rejects per transaction; we keep per file.)
- Envelope issues use the existing issue columns.
- SNIP 5 and 7 run as our rules after `IsValid`, not inside it through EdiFabric's code-list maps: a 999 should carry
  SNIP 1–4 only, and whatever runs inside `IsValid` would end up in one.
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
  and it reports each missing segment once, from SNIP 2 (see
  [MissingSegmentTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/MissingSegmentTests.cs)).
- A rule with nothing to judge returns no issues: with no NM1 there's no NM102, so the subscriber ID rule says nothing.
- A rule that requires a segment reports it missing: "SBR02 `18` → subscriber DMG present" does. (`IsValid` never
  reports a missing situational segment.)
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
- Every issue from a claim or a service line names its claim (CLM01), in `ValidationIssue.ClaimId`.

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

- ISA08 says `161264154` and GS03 says `161216454`. Meritain's 837I guide uses `161216454` for both, so this is
  probably a typo: confirm it before configuring.
- Meritain sends 999 acknowledgments, and 277CA ones on request. We don't produce acknowledgments in this phase.
