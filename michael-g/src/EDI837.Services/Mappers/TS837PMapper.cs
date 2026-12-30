using EDI837.Common.Models;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;
using System.Globalization;

namespace EDI837.Services.Mappers;

public static class TS837PMapper
{
    public static Edi837Transaction ToDomainModel(
        ISA isa,
        GS gs,
        TS837P tx,
        string? fileName = null,
        string? rawX12Content = null
    )
    {
        var model = new Edi837Transaction
        {
            SenderId = isa.InterchangeSenderID_6?.Trim() ?? string.Empty,
            ReceiverId = isa.InterchangeReceiverID_8?.Trim() ?? string.Empty,
            IsaControlNumber = isa.InterchangeControlNumber_13?.Trim() ?? string.Empty,
            GsControlNumber = gs.GroupControlNumber_6?.Trim() ?? string.Empty,
            StControlNumber = tx.ST?.TransactionSetControlNumber_02?.Trim() ?? string.Empty,
            BhtOriginatorId = tx.BHT_BeginningOfHierarchicalTransaction?.SubmitterTransactionIdentifier_03?.Trim() ?? string.Empty,
            TransactionDate = ParseEdiDateOnly(tx.BHT_BeginningOfHierarchicalTransaction?.TransactionSetCreationDate_04),
            FileName = fileName,
            RawX12Content = rawX12Content
        };

        if (tx.Loop2000A is null)
        {
            return model;
        }

        foreach (var loop2000A in tx.Loop2000A)
        {
            // Loop 2010AA lives inside loop2000A.AllNM1
            var loop2010AA = loop2000A.AllNM1?.Loop2010AA;
            var nm1Billing = loop2010AA?.NM1_BillingProviderName;
            var billingNpi = nm1Billing?.IdentificationCodeQualifier_08 == "XX"
                ? nm1Billing.ResponseContactIdentifier_09?.Trim() ?? string.Empty
                : string.Empty;

            if (loop2000A.Loop2000B is null)
            {
                continue;
            }

            foreach (var loop2000B in loop2000A.Loop2000B)
            {
                // Loop 2010BA lives inside loop2000B.AllNM1
                var loop2010BA = loop2000B.AllNM1?.Loop2010BA;
                var nm1Subscriber = loop2010BA?.NM1_SubscriberName;
                var subscriberMemberId = nm1Subscriber?.IdentificationCodeQualifier_08 == "MI"
                    ? nm1Subscriber.ResponseContactIdentifier_09?.Trim()
                    : null;

                // Branch 1: Patient IS the Subscriber (Loop 2000B -> Loop 2300)
                if (loop2000B.Loop2300 is not null)
                {
                    foreach (var loop2300 in loop2000B.Loop2300)
                    {
                        model.Claims.Add(
                            MapClaim(
                                loop2010AA,
                                loop2010BA,
                                loop2000C: null,
                                loop2300,
                                billingNpi,
                                subscriberMemberId
                            )
                        );
                    }
                }

                // Branch 2: Patient IS a Dependent (Loop 2000B -> Loop 2000C -> Loop 2300)
                if (loop2000B.Loop2000C is not null)
                {
                    foreach (var loop2000C in loop2000B.Loop2000C)
                    {
                        if (loop2000C.Loop2300 is null)
                        {
                            continue;
                        }

                        foreach (var loop2300 in loop2000C.Loop2300)
                        {
                            model.Claims.Add(
                                MapClaim(
                                    loop2010AA,
                                    loop2010BA,
                                    loop2000C,
                                    loop2300,
                                    billingNpi,
                                    subscriberMemberId
                                )
                            );
                        }
                    }
                }
            }
        }

        return model;
    }

    private static Edi837Claim MapClaim(
        Loop_2010AA_837P? billingProviderLoop,
        Loop_2010BA_837P? subscriberLoop,
        Loop_2000C_837P? loop2000C,
        Loop_2300_837P loop2300,
        string billingNpi,
        string? subscriberMemberId)
    {
        var clm = loop2300.CLM_ClaimInformation;

        // REF_OtherPayerClaimControlNumber uses MemberGrouporPolicyNumber_02 for element 02
        var payerIcn = loop2300.AllREF?.REF_PayerClaimControlNumber?.MemberGrouporPolicyNumber_02?.Trim();

        // Compute earliest Service From Date across Loop 2400 DTP*472 lines
        var statementFromDate = ResolveStatementFromDate(loop2300);

        var selfContainedPayload = new
        {
            BillingProvider = billingProviderLoop,
            Subscriber = subscriberLoop,
            Patient = loop2000C,
            Claim = loop2300
        };

        return new Edi837Claim
        {
            BillingProviderNpi = billingNpi,
            PatientControlNumber = clm?.PatientControlNumber_01?.Trim() ?? string.Empty,
            StatementFromDate = statementFromDate,
            ClaimFrequencyCode = clm?.HealthCareServiceLocationInformation_05?.ClaimFrequencyTypeCode_03?.Trim() ?? "1",
            PayerClaimControlNum = payerIcn,
            SubscriberMemberId = subscriberMemberId,
            TotalClaimCharge = decimal.TryParse(clm?.TotalClaimChargeAmount_02, out var charge)
                ? charge
                : 0m,
            RawClaimPayload = selfContainedPayload
        };
    }

    private static DateOnly ResolveStatementFromDate(Loop_2300_837P loop2300)
    {
        if (loop2300.Loop2400 is null) return DateOnly.MinValue;

        var dates = new List<DateOnly>();

        foreach (var line in loop2300.Loop2400)
        {
            var dtp = line.AllDTP?.DTP_Date_ServiceDate;
            var rawPeriod = dtp?.DateTimePeriod_03?.Trim();
            if (string.IsNullOrWhiteSpace(rawPeriod))
            {
                continue;
            }

            var startToken = dtp?.DateTimePeriodFormatQualifier_02 == "RD8" && rawPeriod.Contains('-')
                ? rawPeriod.Split('-')[0]
                : rawPeriod;

            if (ParseEdiDateOnly(startToken) is { } parsedDate)
            {
                dates.Add(parsedDate);
            }
        }

        return dates.Count > 0 ? dates.Min() : DateOnly.MinValue;
    }

    private static DateOnly? ParseEdiDateOnly(string? raw)
        => DateOnly.TryParseExact(raw?.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}