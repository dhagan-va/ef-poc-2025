# Segment positions: how EdiFabric numbers segments, and why our rules do the same

> Every issue we store can point at a segment by its position, in the `SegmentPosition` column. This document explains
> where that number comes from, when it differs from the segment's place in the file, and why our own rules use the
> same number anyway.
>
> Measured with EdiFabric 11.1.0 and EdiFabric.Templates.Hipaa 3.0.1, on edited copies of
> [`samples/837p-sample.edi`](../samples/837p-sample.edi), on 2026-12-07.
>
> **Related:** the [Phase 3 plan](Phase%203%20Plan.md) ("The walk", "Where an issue points") and
> [ValidationIssue-Design](ValidationIssue-Design.md) (the columns of an issue).

1. [What a position is](#1-what-a-position-is)
2. [How EdiFabric counts](#2-how-edifabric-counts)
3. [Where the count and the file differ](#3-where-the-count-and-the-file-differ)
4. [The walk counts the same way](#4-the-walk-counts-the-same-way)
5. [Explaining positions to a sender](#5-explaining-positions-to-a-sender)
6. [How this was checked](#6-how-this-was-checked)

## 1. What a position is

A position numbers the segments of one transaction: ST is 1, and SE is the last. Each transaction starts again at 1.
Here is the sample's transaction, numbered, with the loop each segment belongs to:

```
 1  ST*837*1239*005010X222A1
 2  BHT*0019*00*010*20170617*1741*CH
 3  NM1*41*2*SUBMITTER*****46*ABC123              1000A   submitter
 4  PER*IC*BOB SMITH*TE*4805551212                1000A
 5  NM1*40*2*RECEIVER*****46*44556                1000B   receiver
 6  HL*1**20*1                                    2000A   billing provider
 7  NM1*85*2*BILLING PROVIDER*****XX*1122334455   2010AA
 8  N3*1234 SOME ROAD                             2010AA
 9  N4*CHICAGO*IL*606739999                       2010AA
10  REF*EI*999999999                              2010AA
11  HL*2*1*22*0                                   2000B   subscriber 1
12  SBR*P*18*******12                             2000B
13  NM1*IL*1*BLOGGS*JOE****MI*1234567890          2010BA  the subscriber's name
14  N3*1 SOME BLVD                                2010BA
15  N4*CHICAGO*IL*606129998                       2010BA
16  DMG*D8*19570111*M                             2010BA
17  NM1*PR*2*PAYER*****PI*12345                   2010BB  the payer's name
18  N3*1 PAYER WAY                                2010BB
19  N4*ST LOUIS*MO*212441850                      2010BB
20  REF*2U*W1014                                  2010BB
21  CLM*1000A*140***19:B:1*Y*A*Y*Y                2300    claim 1000A
22  HI*ABK:I10                                    2300
23  LX*1                                          2400    its service line
24  SV1*HC:99213*140*UN*1***1                     2400
25  DTP*472*D8*20151124                           2400
26  HL*3*1*22*0                                   2000B   subscriber 2
27  SBR*P*18*******12                             2000B
28  NM1*IL*1*BLOGGS*FRED****MI*9876543201         2010BA
29  N3*1 ANOTHER STR                              2010BA
30  N4*CHICAGO*IL*606129998                       2010BA
31  DMG*D8*19700601*M                             2010BA
32  NM1*PR*2*PAYER*****PI*12345                   2010BB
33  N3*1 PAYER WAY                                2010BB
34  N4*ST LOUIS*MO*212441850                      2010BB
35  REF*2U*W1014                                  2010BB
36  CLM*1001A*140***19:B:1*Y*A*Y*Y                2300    claim 1001A
37  HI*ABK:I10                                    2300
38  LX*1                                          2400
39  SV1*HC:99213*140*UN*1***1                     2400
40  DTP*472*D8*20151124                           2400
41  SE*41*1239
```

So in this transaction, position 24 is claim 1000A's SV1. For this file, a position is simply the segment's number in
the transaction, and that holds for every file whose segments come in the implementation guide's order. The rest of
this document is about the files where they don't.

## 2. How EdiFabric counts

### 2.1 The reader turns the file into a tree

EdiFabric's `X12Reader` doesn't keep the file's lines. It reads them into an **object tree**: one C# object per
segment, and a list for each loop that repeats. The shape of the tree comes from a **template**, a set of C# classes
that describes the 837P, one class per loop and per segment. The template is EdiFabric's model of the implementation
guide; we use it as the compiled package EdiFabric.Templates.Hipaa.

Each property of a template class carries a `[Pos]` attribute, its place in the order. The transaction's own class,
`TS837P`, has five:

```
TS837P
  Pos 1  ST
  Pos 2  BHT_BeginningOfHierarchicalTransaction
  Pos 3  AllNM1           the submitter (1000A) and the receiver (1000B)
  Pos 4  Loop2000A        a list: one item per billing provider
  Pos 5  SE
```

The subscriber's loop, `Loop_2000B_837P`, has six:

```
Loop_2000B_837P
  Pos 1  HL_SubscriberHierarchicalLevel
  Pos 2  SBR_SubscriberInformation
  Pos 3  PAT_PatientInformation
  Pos 4  AllNM1           the subscriber's name (2010BA) and the payer's (2010BB)
  Pos 5  Loop2300         a list: the subscriber's claims
  Pos 6  Loop2000C        a list: the dependents
```

### 2.2 `IsValid` counts the tree

The positions in `IsValid`'s errors are what you get by visiting the tree in `[Pos]` order, depth first, and
numbering every segment you meet: ST is 1, the BHT 2, then everything inside `AllNM1`, then each billing provider with
everything under it, and so on down to SE.

So EdiFabric doesn't count the file. It counts the tree, in the template's order. When the file comes in the same
order, the two counts agree: for the sample above, all 41 positions are the same.

### 2.3 `All` groups: where the order is free

The tree can hold a file's segments in another order than they were sent. That happens in an **`All` group**: a
template class marked `[All]`, whose members EdiFabric accepts in any order.

Take the transaction's first `AllNM1`. The submitter (1000A) and the receiver (1000B) are both NM1 loops in the same
place, told apart only by NM101 (`41` or `40`). The template wraps them in `All_NM1_837P_6`:

```
All_NM1_837P_6   [All]
  Pos 1  Loop1000A        NM1*41, the submitter
  Pos 2  Loop1000B        NM1*40, the receiver
```

A file may send the receiver first, and EdiFabric reads it without complaint. But the tree still stores 1000A at
Pos 1, so the count visits the submitter first.

The 837P template has 24 `All` groups. Six hold NM1 loops; the other eighteen hold segments that repeat with
different qualifiers, such as a claim's dates (DTP) and references (REF):

| Where | What a sender may put in any order |
|---|---|
| Before the billing provider | the submitter (1000A) and the receiver (1000B) |
| Billing provider (2000A) | the name loops 2010AA, 2010AB and 2010AC; the REFs inside 2010AA, and inside 2010AC |
| Subscriber (2000B) | the subscriber's name (2010BA) and the payer's (2010BB); the REFs inside each |
| Patient (2000C) | the REFs inside 2010CA |
| Claim (2300) | its DTPs (16 kinds), REFs (14 kinds), CRCs and HIs; the provider loops 2310A to 2310F |
| Other subscriber (2320) | its AMTs; the loops 2330A to 2330G; the REFs inside 2330B |
| Service line (2400) | its DTPs (10 kinds), REFs (9 kinds), PWKs, CRCs, QTYs, AMTs and NTEs; the provider loops 2420A to 2420H |

## 3. Where the count and the file differ

Two things make the tree's order differ from the file's: an `All` group sent in another order, and a segment the
reader drops. The examples below are real: edited copies of the sample, validated with `IsValid` at SNIP 4. `XXX…`
stands for a 70-character value, too long for its element, put there so that `IsValid` reports an error at that
segment.

### 3.1 An `All` group in another order

**Example A: the receiver before the submitter.** The file sends 1000B before 1000A, and the submitter's contact name
(PER02) is too long:

| Position | The file, as sent | The tree, as EdiFabric counts |
|---|---|---|
| 2 | `BHT*0019*00*010*20170617*1741*CH` | `BHT*0019*00*010*20170617*1741*CH` |
| 3 | `NM1*40*2*RECEIVER*****46*44556` | `NM1*41*2*SUBMITTER*****46*ABC123` |
| 4 | `NM1*41*2*SUBMITTER*****46*ABC123` | **`PER*IC*XXX…*TE*4805551212`** |
| 5 | **`PER*IC*XXX…*TE*4805551212`** | `NM1*40*2*RECEIVER*****46*44556` |
| 6 | `HL*1**20*1` | `HL*1**20*1` |

`IsValid` reports **PER at 4**, loop 1000A, element 2, too long. In the file, position 4 is the submitter's NM1, and
the PER is at 5.

**Example B: the payer before the subscriber.** The file sends 2010BB before 2010BA, and the subscriber's last name
(NM103) is too long:

| Position | The file, as sent | The tree, as EdiFabric counts |
|---|---|---|
| 12 | `SBR*P*18*******12` | `SBR*P*18*******12` |
| 13 | `NM1*PR*2*PAYER*****PI*12345` | **`NM1*IL*1*XXX…*JOE****MI*1234567890`** |
| 14 | `N3*1 PAYER WAY` | `N3*1 SOME BLVD` |
| 15 | `N4*ST LOUIS*MO*212441850` | `N4*CHICAGO*IL*606129998` |
| 16 | `REF*2U*W1014` | `DMG*D8*19570111*M` |
| 17 | **`NM1*IL*1*XXX…*JOE****MI*1234567890`** | `NM1*PR*2*PAYER*****PI*12345` |
| 18 | `N3*1 SOME BLVD` | `N3*1 PAYER WAY` |
| 19 | `N4*CHICAGO*IL*606129998` | `N4*ST LOUIS*MO*212441850` |
| 20 | `DMG*D8*19570111*M` | `REF*2U*W1014` |
| 21 | `CLM*1000A*140***19:B:1*Y*A*Y*Y` | `CLM*1000A*140***19:B:1*Y*A*Y*Y` |

`IsValid` reports **NM1 at 13**, loop 2010BA, element 3, too long. In the file, position 13 is the *payer's* NM1: the
number points at a real NM1, but the wrong one. Only the loop, 2010BA, says it's the subscriber's.

In both files, `IsValid` found nothing but the long value: EdiFabric accepts either order. Two things to notice:

- **Positions change only inside the group.** Before it (up to 2, up to 12) and after it (from 6, from 21), the two
  counts agree, because the group holds the same segments in either order.
- **Segment groups work the same way.** A claim that sends its prior authorization (`REF*G1`) before its referral
  number (`REF*9F`) gets those two positions swapped, because the template lists the referral first. This follows from
  the same `[All]` attribute; it wasn't run separately.

### 3.2 After a segment the reader drops

A segment that the reader can't place in the template is left out of the tree and reported as `UnexpectedSegment`.

**Example C: a stray segment in a claim.** The file has a `ZZZ*1` after claim 1000A's HI, and subscriber 2's last
name is too long:

| Position | The file, as sent | The tree, as EdiFabric counts |
|---|---|---|
| 22 | `HI*ABK:I10` | `HI*ABK:I10` |
| 23 | **`ZZZ*1`** | `LX*1` |
| 24 | `LX*1` | `SV1*HC:99213*140*UN*1***1` |
| 25 | `SV1*HC:99213*140*UN*1***1` | `DTP*472*D8*20151124` |
| 26 | `DTP*472*D8*20151124` | `HL*3*1*22*0` |
| 27 | `HL*3*1*22*0` | `SBR*P*18*******12` |
| 28 | `SBR*P*18*******12` | **`NM1*IL*1*XXX…*FRED****MI*9876543201`** |
| 29 | **`NM1*IL*1*XXX…*FRED****MI*9876543201`** | `N3*1 ANOTHER STR` |
| … | … | … |
| 41 | `DTP*472*D8*20151124` | `SE*42*0004` |
| 42 | `SE*42*0004` | |

`IsValid` reports two errors, counted two different ways:

- **ZZZ at 23**, `UnexpectedSegment`. A dropped segment is reported at its place in the *file*: it has no place in the
  tree.
- **NM1 at 28**, element 3, too long. Every segment after the dropped one sits in the tree one place earlier than in
  the file: subscriber 2's NM1 is the file's 29th segment.

`IsValid` also reports `SegmentsCountNotMatching`, though SE01 (42) is right for the file: EdiFabric compares SE01
with the 41 segments it kept. Each dropped segment moves every later position back by one, to the end of the
transaction.

The repository has a real file like this: in
[`837-sample-file-unexpected-segment.edi`](../samples/837-sample-file-unexpected-segment.edi), the rendering
provider's PRV comes before its NM1 instead of after it, and EdiFabric reports it at 22, its place in the file
([ValidationIssue-Design §4](ValidationIssue-Design.md#4-telling-the-level-from-the-nulls)). An error after it would be
one position early.

### 3.3 A missing segment

A required segment that isn't there gets the position it would have had: right after the segment before it. With both
claims' HIs removed from the sample, `IsValid` reports **HI at 22**, right after the first CLM at 21, and **HI at 36**,
right after the second CLM at 35. The file has the LX at those positions now
([MissingSegmentTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/MissingSegmentTests.cs)). Nothing
else moves: a missing segment takes no place in either count.

### 3.4 In short

| What happened | Before it | At it | After it |
|---|---|---|---|
| An `All` group sent in another order | same as the file | shuffled within the group | same as the file |
| A segment the reader dropped | same as the file | its error gives the file's position | one less than the file, for each segment dropped so far |
| A required segment missing | same as the file | reported at the next segment's position | same as the file |

## 4. The walk counts the same way

### 4.1 The walk

Our own rules run after `IsValid`, in **the walk**: one pass through each transaction, level by level, from the
transaction down to each billing provider, subscriber, claim and service line ("The walk" in the
[Phase 3 plan](Phase%203%20Plan.md#the-walk)). At each level, the walk hands the rules of that level a **scope**: the
loop object they check, and links to the levels above. A rule reports an issue by passing the segment object it's
judging:

```csharp
yield return scope.Issue(sv1, 7, "InvalidDiagnosisPointer",
    $"points to diagnosis {n}, which the claim doesn't have.", component: i + 1);
```

The rule doesn't count anything. Before the walk, a **`SegmentIndex`** numbers every segment object of the
transaction, and `Issue` looks the object up in it.

### 4.2 The index counts the tree, like `IsValid`

The index visits the tree as section 2.2 describes: properties in `[Pos]` order, depth first, ST = 1. For each
segment object it records the segment's ID (from its class's `[Segment]` attribute), its position, and its loop (from
the loop class's name: `Loop_2400_837P` gives `2400`). The code is in the plan, under "Where an issue points".

Say claim 1000A's line pointed to diagnoses 1 and 3 (`SV1*HC:99213*140*UN*1***1:3`), while the claim has only one.
The pointer rule's issue would be:

| `Segment` | `SegmentPosition` | `LoopId` | `ElementPosition` | `ClaimId` | `Message` |
|---|---|---|---|---|---|
| `SV1` | `24` | `2400` | `7` | `1000A` | `SV107-2: points to diagnosis 3, which the claim doesn't have.` |

A segment that's missing has no object to look up. For it, `Missing` takes the segment before it and gives the next
position, as `IsValid` does (section 3.3).

### 4.3 Why EdiFabric's way

The plan decides that our positions follow EdiFabric's count. The reasons:

1. **One numbering per transaction.** A transaction's issues come from EdiFabric and from our rules, side by side in
   the same table. If our rules counted the file, one segment could get two numbers in one transaction: in example B,
   the subscriber's NM1 would be 13 in EdiFabric's row and 17 in ours, and a reader couldn't tell which count a row
   uses. The same goes for acknowledgments: a 999 built by EdiFabric's AckMan carries EdiFabric's positions (IK302).
2. **EdiFabric's numbers can't be changed.** They come with `IsValid`'s errors. For every row to follow the file, we'd
   have to rewrite EdiFabric's positions as well as count our own.
3. **The tree has lost the file's order.** After reading, an `All` group's members sit in the template's order, and a
   dropped segment isn't there at all. Counting the file would mean reading the raw text again and matching each tree
   segment to its place in it. That's deferred ("Positions that follow the file" in the plan).
4. **The other columns still find the segment.** Every row names the segment's ID, its loop and the element, and in a
   claim or a line, the claim (CLM01). In example B, "NM1 in loop 2010BA" is the subscriber's name whatever the
   number says.

In example C, only some of our rules run anyway: an unexpected segment is a structural error, so the gate skips our
rules that compare values for that transaction. The list rules that still run use the same count as EdiFabric's rows.

The price is the one this document is about: in a file that's valid but orders an `All` group differently, both
EdiFabric's rows and ours give the template's position, which the sender may not recognize. Section 5 is how to
explain it to them.

## 5. Explaining positions to a sender

A sender knows their file, not EdiFabric's templates. In a report, a companion guide or an acknowledgment's note,
positions can be explained without mentioning templates:

> A segment's position counts the segments of the transaction, starting with ST as 1, in the order the implementation
> guide lists them. If your segments follow that order, the position is the segment's number in your transaction.
> There are two exceptions:
>
> - Where the guide allows segments or loops that share an ID in any order (for example, a claim's REF or DTP
>   segments, or the subscriber's and the payer's names), the position counts them in the guide's order.
> - After a segment reported as unexpected, each position is one less than in your file, for each such segment before
>   it.
>
> The segment ID, the loop and the claim (CLM01) in each issue identify the segment in every case.

A report helps most when it leads with what's always right: "claim 1000A, loop 2400, SV1, element 7" first, and the
position after it.

EdiFabric's template follows the guide's order. For the loops, the IDs show it (1000A before 1000B, 2010BA before
2010BB). For the segment groups, the order hasn't been checked against the guide itself, which X12 sells.

## 6. How this was checked

- **The counts:** four transactions built from the sample (the sample itself, and examples A, B and C), read once with
  EdiFabric 11.1.0 and validated at SNIP 4. Every position `IsValid` reported equals a count of the tree in `[Pos]`
  order, and the sample's 41 positions equal the file's. This was a scratch program, not in the repository.
- **The index:** the plan's `SegmentIndex` code, run on a test tree with all 8,705 segment slots of the 837P filled,
  numbers them in the same order as that count. Plan step 2 adds a test that the index gives the positions `IsValid`
  reports.
- **The template:** the `[Pos]` and `[All]` attributes, read by reflection on EdiFabric.Templates.Hipaa 3.0.1.
- **A missing segment:** [MissingSegmentTests](../tests/EdiConsole.Tests/InterestingThingsAboutEdiFabric/MissingSegmentTests.cs).
