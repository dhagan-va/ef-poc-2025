using EdiConsole.Domain.Tracking;
using EdiConsole.Parsing;
using EdiConsole.Tests.Support;
using EdiConsole.Validation;
using EdiConsole.Validation.Envelope;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace EdiConsole.Tests.Validation;

/// <summary>
/// The envelope checks, with the rules the app registers, on files built in memory: the reader's items go through
/// <see cref="ParsedFileBuilder"/> as they would after a real read. No file is read and no EdiFabric operation is spent.
/// </summary>
public sealed class EnvelopeValidatorTests
{
    private const byte Snip1 = 1;

    [Fact]
    public void A_clean_envelope_has_no_issues()
    {
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001"), Ts837P("0002"), Ge("2", "101"), Iea("1", "000000101"));

        Assert.Empty(Validate(file));
    }

    [Fact]
    public void A_file_with_no_ISA_gets_one_InterchangeHeaderMissing_without_the_readers_words()
    {
        // As for a CSV: the reader returns one error about the file, and nothing else. Its words are only logged.
        var file = Build(ReaderError(ReaderErrorCode.ImproperEndOfFile, "did not find a valid X12 document."));

        var issue = Assert.Single(Validate(file));
        Assert.Equal(("ISA", null, EnvelopeCodes.InterchangeHeaderMissing), (issue.Segment, issue.ElementPosition, issue.Code));
        Assert.Equal("No ISA segment was found, so the file can't be read as X12.", issue.Message);
    }

    [Fact]
    public void An_empty_file_has_no_envelope_issue()
    {
        Assert.Empty(Validate(Build()));                       // the facade reports it as EmptyFile
    }

    [Fact]
    public void A_readers_problem_inside_an_interchange_is_an_envelope_issue_as_it_is()
    {
        // As for an ISA followed by ST: the reader returns the ISA, then this, and stops.
        var file = Build(Isa("000000101"), ReaderError(ReaderErrorCode.InvalidInterchangeContent, "GS was not found."));

        var issue = Assert.Single(Validate(file));
        Assert.Equal(ParseProblem.Unreadable, issue.Code);
        Assert.Equal(
            "The file can't be read: an interchange holds content outside a functional group (GS…GE).", issue.Message);
    }

    [Fact]
    public void IEA02_must_repeat_ISA13_and_IEA01_must_count_the_groups()
    {
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001"), Ge("1", "101"), Iea("2", "000000099"));

        Assert.Equal(
            [
                ("IEA", 2, EnvelopeCodes.InterchangeControlNumberMismatch, "IEA02 000000099 doesn't match ISA13 000000101."),
                ("IEA", 1, EnvelopeCodes.GroupCountMismatch, "IEA01 says 2 functional group(s); interchange 000000101 has 1."),
            ],
            Rows(Validate(file)));
    }

    [Fact]
    public void GE02_must_repeat_GS06_and_GE01_must_count_the_transaction_sets()
    {
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001"), Ge("2", "999"), Iea("1", "000000101"));

        Assert.Equal(
            [
                ("GE", 2, EnvelopeCodes.GroupControlNumberMismatch, "GE02 999 doesn't match GS06 101. Interchange 000000101."),
                ("GE", 1, EnvelopeCodes.TransactionCountMismatch,
                    "GE01 says 2 transaction set(s); group 101 has 1. Interchange 000000101."),
            ],
            Rows(Validate(file)));
    }

    [Fact]
    public void A_count_that_isnt_a_number_is_a_syntax_error_not_a_wrong_count()
    {
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001"), Ge("A", "101"), Iea("B", "000000101"));

        Assert.Equal(
            [
                ("IEA", 1, "InvalidCharacterInDataElement",
                    "IEA01 (data element I16): Invalid X12 numeric value B. Interchange 000000101."),
                ("GE", 1, "InvalidCharacterInDataElement",
                    "GE01 (data element 97): Invalid X12 numeric value A. Group 101, interchange 000000101."),
            ],
            Rows(Validate(file)));
    }

    [Fact]
    public void At_SNIP_1_each_segment_is_checked_against_X12_alone()
    {
        // 837-sample-file-2.edi's envelope: X12 allows its ISA07 16, ISA12 00204 and GS01 IN, but GS04 must have 8 digits.
        var isa = Segment<ISA>("ISA*00*          *00*          *14*SENDER1        *16*RECEIVER1      *210929*1421*U*00204*000000001*1*T*>");
        var gs = Segment<GS>("GS*IN*SENDER1*RECEIVER1*210929*1421*000000001*X*005010X222A1");
        var file = Build(isa, gs, Ts837P("000000001"), Ge("1", "000000001"), Iea("1", "000000001"));

        var issue = Assert.Single(Validate(file, snipLevel: 1));
        Assert.Equal(
            ("GS", 4, "InvalidDate",
                "GS04 (data element 373): Invalid date 210929 - date format must be yyyyMMdd. Group 000000001, interchange 000000001."),
            (issue.Segment, issue.ElementPosition, issue.Code, issue.Message));
        Assert.Null(issue.TransactionSetControlNumber);
    }

    [Fact]
    public void From_SNIP_2_the_same_envelope_is_also_checked_against_HIPAAs_lists()
    {
        var isa = Segment<ISA>("ISA*00*          *00*          *14*SENDER1        *16*RECEIVER1      *210929*1421*U*00204*000000001*1*T*>");
        var gs = Segment<GS>("GS*IN*SENDER1*RECEIVER1*210929*1421*000000001*X*005010X222A1");
        var file = Build(isa, gs, Ts837P("000000001"), Ge("1", "000000001"), Iea("1", "000000001"));

        Assert.Equal(
            [
                ("ISA", 7, "InvalidCodeValue",
                    "ISA07 (data element I05): 16 isn't allowed: HIPAA's 837P guide allows 01, 14, 20, 27, 28, 29, 30, 33 or ZZ. Interchange 000000001."),
                ("ISA", 12, "InvalidCodeValue",
                    "ISA12 (data element I11): 00204 isn't allowed: HIPAA's 837P guide allows 00501. Interchange 000000001."),
                ("GS", 1, "InvalidCodeValue",
                    "GS01 (data element 479): IN isn't allowed: HIPAA's 837P guide allows HC. Group 000000001, interchange 000000001."),
                ("GS", 4, "InvalidDate",
                    "GS04 (data element 373): Invalid date 210929 - date format must be yyyyMMdd. Group 000000001, interchange 000000001."),
            ],
            Rows(Validate(file, snipLevel: 2)));
    }

    [Theory]
    [InlineData("ISA", 5, "16", "ISA05 (data element I05): 16 isn't allowed: HIPAA's 837P guide allows 01, 14, 20, 27, 28, 29, 30, 33 or ZZ. Interchange 000000101.")]
    [InlineData("ISA", 7, "16", "ISA07 (data element I05): 16 isn't allowed: HIPAA's 837P guide allows 01, 14, 20, 27, 28, 29, 30, 33 or ZZ. Interchange 000000101.")]
    [InlineData("ISA", 12, "00401", "ISA12 (data element I11): 00401 isn't allowed: HIPAA's 837P guide allows 00501. Interchange 000000101.")]
    [InlineData("ISA", 15, "I", "ISA15 (data element I14): I isn't allowed: HIPAA's 837P guide allows P or T. Interchange 000000101.")]
    [InlineData("GS", 1, "HP", "GS01 (data element 479): HP isn't allowed: HIPAA's 837P guide allows HC. Group 101, interchange 000000101.")]
    [InlineData("GS", 7, "T", "GS07 (data element 455): T isn't allowed: HIPAA's 837P guide allows X. Group 101, interchange 000000101.")]
    [InlineData("GS", 8, "005010X223A2", "GS08 (data element 480): 005010X223A2 isn't allowed: HIPAA's 837P guide allows 005010X222A1. Group 101, interchange 000000101.")]
    public void Each_HIPAA_list_applies_from_SNIP_2(string segment, int position, string value, string message)
    {
        // Each value is one X12 allows, so only HIPAA's list catches it.
        var isa = Isa("000000101");
        var gs = Gs("101");
        if (segment == "ISA") Change(isa, position, value); else Change(gs, position, value);
        var file = Build(isa, gs, Ts837P("0001"), Ge("1", "101"), Iea("1", "000000101"));

        Assert.Empty(Validate(file, snipLevel: 1));
        var issue = Assert.Single(Validate(file, snipLevel: 2));
        Assert.Equal((segment, position, "InvalidCodeValue", message), (issue.Segment, issue.ElementPosition, issue.Code, issue.Message));
    }

    // The partner profile (SNIP 7), as appsettings.json ships it: the reference guide's values.

    [Fact]
    public void An_envelope_with_the_partners_values_passes_at_SNIP_7()
    {
        // Its ISA05 is ZZ: the partner's ISA07 list (30) doesn't narrow ISA05, whose EdiFabric list is ISA07's too.
        Assert.Empty(Validate(PartnerFile(), snipLevel: 7, ShippedProfile));
    }

    [Theory]
    [InlineData("ISA", 1, "03", "ISA01 (data element I01): 03 isn't allowed: the partner's guide allows 00. Interchange 000000101.")]
    [InlineData("ISA", 3, "01", "ISA03 (data element I03): 01 isn't allowed: the partner's guide allows 00. Interchange 000000101.")]
    [InlineData("ISA", 7, "ZZ", "ISA07 (data element I05): ZZ isn't allowed: the partner's guide allows 30. Interchange 000000101.")]
    [InlineData("ISA", 8, "RECEIVER       ", "ISA08 (data element I07): RECEIVER isn't allowed: the partner's guide allows 161264154. Interchange 000000101.")]
    [InlineData("ISA", 11, "|", "ISA11 (data element I65): | isn't allowed: the partner's guide allows ^. Interchange 000000101.")]
    [InlineData("ISA", 16, ">", "ISA16 (data element I15): > isn't allowed: the partner's guide allows :. Interchange 000000101.")]
    [InlineData("GS", 3, "RECEIVER", "GS03 (data element 124): RECEIVER isn't allowed: the partner's guide allows 161216454. Group 101, interchange 000000101.")]
    public void Each_partner_value_applies_from_SNIP_7(string segment, int position, string value, string message)
    {
        // Each value is one HIPAA allows, so only the partner's list catches it: Validate()'s, or for ISA07 our rule's.
        var isa = PartnerIsa("000000101");
        var gs = PartnerGs("101");
        if (segment == "ISA") Change(isa, position, value); else Change(gs, position, value);
        var file = Build(isa, gs, Ts837P("0001"), Ge("1", "101"), Iea("1", "000000101"));

        Assert.Empty(Validate(file, snipLevel: 6, ShippedProfile));
        var issue = Assert.Single(Validate(file, snipLevel: 7, ShippedProfile));
        Assert.Equal((segment, position, "InvalidCodeValue", message), (issue.Segment, issue.ElementPosition, issue.Code, issue.Message));
    }

    // Backs ReceiverQualifierRule's first condition: the partner lists ISA07.
    [Theory]
    [InlineData(true, "ISA07 (data element I05): ZZ isn't allowed: the partner's guide allows 30. Interchange 000000101.")]
    [InlineData(false, null)]                                       // not listed: the partner doesn't narrow it
    public void Only_a_partner_that_lists_ISA07_narrows_it(bool listed, string? expected)
    {
        var issues = Validate(PartnerFile(isa07: "ZZ"), snipLevel: 7, partner =>
        {
            ShippedProfile(partner);
            if (!listed)
                partner.Envelope.Remove(PartnerEnvelopeCodes.Isa07);
        });

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutIsa07(issues));
    }

    // Backs ReceiverQualifierRule's finding. Each row expects the message of the one ISA07 row, or none (null). The
    // message tells who reported it: "the partner's guide" is the rule's; HIPAA's list and a missing value, Validate()'s.
    [Theory]
    [InlineData(7, "30", null)]                                     // the partner's value
    [InlineData(7, "ZZ", "ISA07 (data element I05): ZZ isn't allowed: the partner's guide allows 30. Interchange 000000101.")]
    [InlineData(6, "ZZ", null)]                                     // below SNIP 7: HIPAA's list only
    [InlineData(7, "16", "ISA07 (data element I05): 16 isn't allowed: HIPAA's 837P guide allows 01, 14, 20, 27, 28, 29, 30, 33 or ZZ. Interchange 000000101.")]
    [InlineData(7, "", "ISA07 (data element I05): Mandatory data element I05 in position 7 is missing. Interchange 000000101.")]
    public void ISA07_off_the_partners_list_is_reported_once(byte snipLevel, string isa07, string? expected)
    {
        var issues = Validate(PartnerFile(isa07), snipLevel, ShippedProfile);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutIsa07(issues));
    }

    [Fact]
    public void A_profile_can_list_only_the_elements_it_can_narrow()
    {
        var validator = AppValidation.EnvelopeValidator(partner => partner.Envelope["ISA09"] = ["241201"]);

        var error = Assert.Throws<OptionsValidationException>(() => validator.Validate(PartnerFile(), snipLevel: 7));
        Assert.Equal(
            "Partner:Envelope can list only these elements, in capitals: ISA01, ISA03, ISA07, ISA08, ISA11, ISA16, GS03.",
            error.Message);
    }

    [Fact]
    public void Each_segment_is_checked_with_its_own_settings()
    {
        // GS.Validate() writes GS08's date format (yyyyMMdd) into its settings. Shared, they'd fail the second ISA09,
        // which is a valid YYMMDD.
        var file = Build(
            Isa("000000101"), Gs("1"), Ts837P("0001"), Ge("1", "1"), Iea("1", "000000101"),
            Isa("000000102"), Gs("2"), Ts837P("0001"), Ge("1", "2"), Iea("1", "000000102"));

        Assert.Empty(Validate(file, snipLevel: 2));
    }

    [Fact]
    public void From_SNIP_2_each_transaction_sets_ST03_must_be_its_groups_GS08()
    {
        // An 837P in a group that names the 837I's guide: both the group's GS08 and the mismatch are reported.
        var gs = Change(Gs("101"), 8, "005010X223A2");
        var file = Build(Isa("000000101"), gs, Ts837P("0001", st03: "005010X222A1"), Ge("1", "101"), Iea("1", "000000101"));

        Assert.Empty(Validate(file, snipLevel: 1));
        var issues = Validate(file, snipLevel: 2);
        Assert.Equal(
            [
                ("GS", 8, "InvalidCodeValue",
                    "GS08 (data element 480): 005010X223A2 isn't allowed: HIPAA's 837P guide allows 005010X222A1. Group 101, interchange 000000101."),
                ("GS", 8, EnvelopeCodes.ImplementationReferenceMismatch,
                    "ST03 005010X222A1 of transaction set 0001 doesn't match GS08 005010X223A2 of group 101. Interchange 000000101."),
            ],
            Rows(issues));
        Assert.Equal([null, "0001"], issues.Select(issue => issue.TransactionSetControlNumber));
    }

    [Fact]
    public void An_empty_ST03_isnt_a_mismatch()
    {
        // X12: without ST03, the group's GS08 applies. HIPAA requiring ST03 is IsValid's to say, on the transaction set.
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001", st03: null), Ge("1", "101"), Iea("1", "000000101"));

        Assert.Empty(Validate(file, snipLevel: 2));
    }

    [Fact]
    public void A_file_that_ends_before_its_trailers_is_missing_both()
    {
        var file = Build(Isa("000000101"), Gs("101"), Ts837P("0001"));          // cut off after the transaction set

        Assert.Equal(
            [
                ("IEA", null, EnvelopeCodes.InterchangeTrailerMissing, "Interchange 000000101 has no IEA: the file may be cut off."),
                ("GE", null, EnvelopeCodes.GroupTrailerMissing, "Group 101 has no GE. Interchange 000000101."),
            ],
            Rows(Validate(file)));
    }

    [Fact]
    public void A_trailer_the_reader_never_reached_isnt_missing()
    {
        // As for the 275 sample: ISA, GS, an error about its transaction set, then nothing. Its GE and IEA are in the
        // file, but the reader stopped before them.
        var file = Build(Isa("000000001"), Gs("1"), ReaderError(ReaderErrorCode.InvalidSpecOrAssembly, "No template.", st02: "0001"));

        Assert.Empty(Validate(file));                          // the 275's own problem is a transaction issue, not ours
    }

    [Fact]
    public void But_a_GE_skipped_before_the_reader_stopped_is_missing()
    {
        // Group 1 is closed by the next GS, so its GE is missing from the file. The reader stops inside group 2.
        var file = Build(
            Isa("000000101"), Gs("1"), Ts837P("0001"),
            Gs("2"), ReaderError(ReaderErrorCode.InvalidSpecOrAssembly, "No template.", st02: "0002"));

        var issue = Assert.Single(Validate(file));
        Assert.Equal(("GE", EnvelopeCodes.GroupTrailerMissing, "Group 1 has no GE. Interchange 000000101."), (issue.Segment, issue.Code, issue.Message));
    }

    [Fact]
    public void ST02_must_be_unique_in_its_group_but_not_across_groups()
    {
        var file = Build(
            Isa("000000101"),
            Gs("1"), Ts837P("0001"), Ts837P("0002"), Ts837P("0001"), Ge("3", "1"),
            Gs("2"), Ts837P("0001"), Ge("1", "2"),               // 0001 again, in another group: allowed
            Iea("2", "000000101"));

        var issue = Assert.Single(Validate(file));
        Assert.Equal(
            ("0001", "GS", (int?)null, EnvelopeCodes.DuplicateMessageControlNumber),
            (issue.TransactionSetControlNumber, issue.Segment, issue.ElementPosition, issue.Code));
        Assert.Equal("ST02 0001 appears 2 times in group 1. Interchange 000000101.", issue.Message);
    }

    [Fact]
    public void Each_rule_runs_only_from_its_SNIP_level()
    {
        var rule = new CountingRule(snipLevel: 2);
        var validator = new EnvelopeValidator([], [rule], Options.Create(new PartnerOptions()));
        var file = Build(Isa("000000101"), Gs("101"), Ge("0", "101"), Iea("1", "000000101"));

        validator.Validate(file, snipLevel: 1);
        Assert.Equal(0, rule.Calls);

        validator.Validate(file, snipLevel: 2);
        Assert.Equal(1, rule.Calls);                           // once per group
    }

    // The validator as the app registers it (see ValidationServiceExtensions), with this partner profile (none: empty).
    private static IReadOnlyList<ValidationIssue> Validate(
        ParsedFile file, byte snipLevel = Snip1, Action<PartnerOptions>? partner = null) =>
        AppValidation.EnvelopeValidator(partner).Validate(file, snipLevel);

    private static IEnumerable<(string?, int?, string, string)> Rows(IEnumerable<ValidationIssue> issues) =>
        issues.Select(issue => (issue.Segment, issue.ElementPosition, issue.Code, issue.Message));

    private static ParsedFile Build(params object[] items)
    {
        var builder = new ParsedFileBuilder();
        foreach (var item in items)
            builder.Add(item);
        return builder.Build();
    }

    // Valid envelope segments, as HIPAA's 837P wants them, with the control numbers each test chooses.
    private static ISA Isa(string isa13) =>
        Segment<ISA>($"ISA*00*          *00*          *ZZ*SUBMITTER      *ZZ*RECEIVER       *241201*1200*^*00501*{isa13}*0*T*:");

    private static GS Gs(string gs06) => Segment<GS>($"GS*HC*SUBMITTER*RECEIVER*20241201*1200*{gs06}*X*005010X222A1");

    // The same, with the partner's values (ShippedProfile): ISA07 30, the receiver's IDs in ISA08 and GS03.
    private static ISA PartnerIsa(string isa13) =>
        Segment<ISA>($"ISA*00*          *00*          *ZZ*SUBMITTER      *30*161264154      *241201*1200*^*00501*{isa13}*0*T*:");

    private static GS PartnerGs(string gs06) => Segment<GS>($"GS*HC*SUBMITTER*161216454*20241201*1200*{gs06}*X*005010X222A1");

    private static ParsedFile PartnerFile(string isa07 = "30") =>
        Build(Change(PartnerIsa("000000101"), 7, isa07), PartnerGs("101"), Ts837P("0001"), Ge("1", "101"), Iea("1", "000000101"));

    // The partner profile as appsettings.json ships it, bound as the app binds it.
    private static void ShippedProfile(PartnerOptions partner) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build()
            .GetSection(PartnerOptions.SectionName)
            .Bind(partner);

    // The messages of the rows about ISA07.
    private static IEnumerable<string> AboutIsa07(IEnumerable<ValidationIssue> issues) =>
        issues.Where(issue => issue is { Segment: "ISA", ElementPosition: 7 }).Select(issue => issue.Message);

    private static TS837P Ts837P(string st02, string? st03 = null) =>
        new() { ST = new ST { TransactionSetControlNumber_02 = st02, ImplementationConventionPreference_03 = st03 } };

    private static GE Ge(string ge01, string ge02) => Segment<GE>($"GE*{ge01}*{ge02}");

    private static IEA Iea(string iea01, string iea02) => Segment<IEA>($"IEA*{iea01}*{iea02}");

    // A segment from its X12 text, as the reader fills it: element N goes into the property whose name ends in _N.
    private static T Segment<T>(string text) where T : new()
    {
        var segment = new T();
        var elements = text.Split('*');
        for (var position = 1; position < elements.Length; position++)
            Change(segment, position, elements[position]);
        return segment;
    }

    // One element of a segment, e.g. Change(isa, 12, "00204") for ISA12.
    private static T Change<T>(T segment, int position, string value)
    {
        var property = typeof(T).GetProperties().Single(p => p.Name.EndsWith($"_{position}") || p.Name.EndsWith($"_{position:00}"));
        property.SetValue(segment, value);
        return segment;
    }

    private static ReaderErrorContext ReaderError(ReaderErrorCode code, string message, string? st02 = null) =>
        new(new Exception(message), code, 0, st02 is null ? null : new MessageErrorContext("275", st02, "005010", "X215", ""));

    private sealed class CountingRule(byte snipLevel) : IValidationRule<GroupScope>
    {
        public int Calls { get; private set; }

        public byte? SnipLevel => snipLevel;

        public IEnumerable<ValidationIssue> Check(GroupScope scope)
        {
            Calls++;
            return [];
        }
    }
}
