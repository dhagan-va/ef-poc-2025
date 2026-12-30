using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EDI837.Services.Tests.Helpers;


internal static class Test837PBuilder
{
    public static (ISA Isa, GS Gs, TS837P Tx) CreateValidTransaction(
        string senderId = "1234567",
        string receiverId = "11111",
        string isaControl = "000000101",
        string gsControl = "101",
        string stControl = "0021",
        string bhtOriginator = "147383",
        string billingNpi = "6713646052",
        string patientControlNum = "33170799",
        string serviceDate = "20251003",
        string chargeAmount = "100.00")
    {
        var isa = new ISA
        {
            InterchangeSenderID_6 = senderId.PadRight(15),
            InterchangeReceiverID_8 = receiverId.PadRight(15),
            InterchangeControlNumber_13 = isaControl
        };

        var gs = new GS
        {
            GroupControlNumber_6 = gsControl
        };

        var tx = new TS837P
        {
            ST = new() { TransactionSetControlNumber_02 = stControl },
            BHT_BeginningOfHierarchicalTransaction = new()
            {
                SubmitterTransactionIdentifier_03 = bhtOriginator,
                TransactionSetCreationDate_04 = "20251015"
            },
            Loop2000A =
            [
                new()
                {
                    AllNM1 = new()
                    {
                        Loop2010AA = new()
                        {
                            NM1_BillingProviderName = new()
                            {
                                IdentificationCodeQualifier_08 = "XX",
                                ResponseContactIdentifier_09 = billingNpi
                            }
                        }
                    },
                    Loop2000B =
                    [
                        new()
                        {
                            AllNM1 = new()
                            {
                                Loop2010BA = new()
                                {
                                    NM1_SubscriberName = new()
                                    {
                                        IdentificationCodeQualifier_08 = "MI",
                                        ResponseContactIdentifier_09 = "TV87358424209"
                                    }
                                }
                            },
                            Loop2300 =
                            [
                                new()
                                {
                                    CLM_ClaimInformation = new()
                                    {
                                        PatientControlNumber_01 = patientControlNum,
                                        TotalClaimChargeAmount_02 = chargeAmount,
                                        HealthCareServiceLocationInformation_05 = new()
                                        {
                                            ClaimFrequencyTypeCode_03 = "1"
                                        }
                                    },
                                    Loop2400 =
                                    [
                                        new()
                                        {
                                            AllDTP = new()
                                            {
                                                DTP_Date_ServiceDate = new()
                                                {
                                                    DateTimePeriodFormatQualifier_02 = "D8",
                                                    DateTimePeriod_03 = serviceDate
                                                }
                                            }
                                        }
                                    ]
                                }
                            ]
                        }
                    ]
                }
            ]
        };

        return (isa, gs, tx);
    }

    public const string RawEdi = @"ISA*00*          *00*          *ZZ*1234567        *ZZ*11111          *170508*1141*^*00501*000000101*1*P*:~
GS*HC*XXXXXXX*XXXXX*20170617*1741*101*X*005010X222A1~
ST*837*0021*005010X222A1~
BHT*0019*00*147383*20251015*1023*CH~
NM1*41*2*HARBOR CLAIMS SERVICES*****46*FWJ23~
PER*IC*VICTOR*TE*7205559163*EX*487~
NM1*40*2*SUMMIT CARE INSURANCE*****46*28652DKL~
HL*1**20*1~
PRV*BI*PXC*203BF0100Y~
NM1*85*2*PINECREST PHYSICIANS*****XX*6713646052~
N3*3100 COMMERCE PARKWAY~
N4*CLINTON*FL*33313~
REF*EI*718106016~
NM1*87*2*Silverlake Orthopedics~
N3*612 WESTGATE ROAD~
N4*CLINTON*FL*33313~
HL*2*1*22*1~
SBR*P**1813-QX******CI~
NM1*IL*1*HARPER*HANNA****MI*TV87358424209~
DMG*D8*19620501*F~
NM1*PR*2*SUMMIT CARE INSURANCE*****PI*810507456~
REF*G2*EP5548~
HL*3*2*23*0~
PAT*19~
NM1*QC*1*HARPER*GRACE~
N3*58 MILLSTONE COURT~
N4*CLINTON*FL*33922~
DMG*D8*19920501*M~
CLM*33170799*100***11:B:1*Y*A*Y*I~
REF*D9*43520348724143811~
HI*BK:0340*BF:V7389~
LX*1~
SV1*HC:99213*40*UN*1***1~
DTP*472*D8*20251003~
LX*2~
SV1*HC:87070*15*UN*1***1~
DTP*472*D8*20251003~
LX*3~
SV1*HC:99214*35*UN*1***2~
DTP*472*D8*20251010~
LX*4~
SV1*HC:86663*10*UN*1***2~
DTP*472*D8*20251010~
SE*42*0021~
GE*1*101~
IEA*1*000000101~";
}