using Seyal.Domain.Enums;

namespace Seyal.Domain.Constants;

public record TaxFieldDefinition(string Key,
                                 string Label,
                                 string Type, // "string", "date", "number"
                                 bool IsRequired,
                                 string? RegexPattern = null,
                                 string? RegexError = null);

public static class TaxDeclarationMetadataRegistry
{
    public static readonly Dictionary<InvestmentType, List<TaxFieldDefinition>> Requirements = new()
    {
        // --- Section 80C (Basic Investments) ---
        {
            InvestmentType.Lic,
            [
                new("InsurerName", "Name of Life Insurance Organization", "string", true),
                new("PolicyNumber", "Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.Ppf,
            [
                new("BankOrPostOffice", "Name of Bank / Post Office", "string", true),
                new("AccountNumber", "PPF Account Number", "string", true)
            ]
        },
        {
            InvestmentType.Ulip,
            [
                new("ProviderName", "Name of Provider", "string", true),
                new("PolicyNumber", "ULIP Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.MutualFund,
            [
                new("FundName", "Name of ELSS Mutual Fund", "string", true),
                new("FolioNumber", "Folio Number", "string", true)
            ]
        },

        // --- Section 24(b) & 80EE/EEA/EEB (Loans) ---
        {
            InvestmentType.HomeLoanInterestSelfOccupied,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new(
                    "LenderPan",
                    "PAN of the Lender",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("LoanAccountNumber", "Loan Account Number", "string", true)
            ]
        },
        {
            InvestmentType.HomeLoanInterestLetOut,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new(
                    "LenderPan",
                    "PAN of the Lender",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("LoanAccountNumber", "Loan Account Number", "string", true)
            ]
        },
        {
            InvestmentType.HigherEducationLoanInterest,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new("LoanAccountNumber", "Loan Account Number", "string", true)
            ]
        },
        {
            InvestmentType.FirstHomeLoanInterest,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new(
                    "LenderPan",
                    "PAN of the Lender",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("LoanAccountNumber", "Loan Account Number", "string", true)
            ]
        },
        {
            InvestmentType.AffordableHousingLoanInterest,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new(
                    "LenderPan",
                    "PAN of the Lender",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("LoanAccountNumber", "Loan Account Number", "string", true)
            ]
        },
        {
            InvestmentType.ElectricVehicleLoanInterest,
            [
                new("LenderName", "Name of the Bank / Institution", "string", true),
                new("LoanAccountNumber", "Loan Account Number", "string", true),
                new("VehicleRegistrationNumber", "Vehicle Registration Number", "string", true)
            ]
        },

        // --- Section 80D (Health Insurance & Medical) ---
        {
            InvestmentType.MediclaimSelf,
            [
                new("InsurerName", "Name of the Insurer", "string", true),
                new("PolicyNumber", "Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.MediclaimSelfSenior,
            [
                new("InsurerName", "Name of the Insurer", "string", true),
                new("PolicyNumber", "Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.MediclaimSelfParents,
            [
                new("InsurerName", "Name of the Insurer", "string", true),
                new("PolicyNumber", "Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.MediclaimSelfParentsSenior,
            [
                new("InsurerName", "Name of the Insurer", "string", true),
                new("PolicyNumber", "Policy Number", "string", true)
            ]
        },
        {
            InvestmentType.PreventiveHealthCheckup,
            [new("HospitalName", "Name of Clinic / Hospital", "string", true)]
        },
        {
            InvestmentType.PreventiveHealthCheckupParents,
            [new("HospitalName", "Name of Clinic / Hospital", "string", true)]
        },
        {
            InvestmentType.MedicalBillsSelfSenior,
            [new("HospitalName", "Name of Clinic / Hospital", "string", true)]
        },
        {
            InvestmentType.MedicalBillsParentSenior,
            [new("HospitalName", "Name of Clinic / Hospital", "string", true)]
        },

        // --- Section 80DD / 80U (Disability) ---
        {
            InvestmentType.TreatDisability,
            [
                new("DisabilityType", "Type of Disability", "string", true),
                new("DependentName", "Name of Dependent", "string", true),
                new(
                    "DependentPan",
                    "PAN of Dependent",
                    "string",
                    false,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("Form10IaAck", "Form 10-IA Acknowledgment No.", "string", false)
            ]
        },
        {
            InvestmentType.TreatDisabilitySevere,
            [
                new("DisabilityType", "Type of Disability", "string", true),
                new("DependentName", "Name of Dependent", "string", true),
                new(
                    "DependentPan",
                    "PAN of Dependent",
                    "string",
                    false,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("Form10IaAck", "Form 10-IA Acknowledgment No.", "string", false)
            ]
        },
        {
            InvestmentType.SelfDisability,
            [
                new("DisabilityType", "Type of Disability", "string", true),
                new("UdidNumber", "UDID Number", "string", false),
                new("Form10IaAck", "Form 10-IA Acknowledgment No.", "string", false)
            ]
        },
        {
            InvestmentType.SelfDisabilitySevere,
            [
                new("DisabilityType", "Type of Disability", "string", true),
                new("UdidNumber", "UDID Number", "string", false),
                new("Form10IaAck", "Form 10-IA Acknowledgment No.", "string", false)
            ]
        },

        // --- Section 80DDB (Specified Diseases) ---
        {
            InvestmentType.MedicalExp,
            [
                new("DiseaseName", "Name of Disease", "string", true),
                new("DoctorName", "Doctor/Hospital Name", "string", true)
            ]
        },
        {
            InvestmentType.MedicalExpSenior,
            [
                new("DiseaseName", "Name of Disease", "string", true),
                new("DoctorName", "Doctor/Hospital Name", "string", true)
            ]
        },
        {
            InvestmentType.MedicalExpSuperSenior,
            [
                new("DiseaseName", "Name of Disease", "string", true),
                new("DoctorName", "Doctor/Hospital Name", "string", true)
            ]
        },

        // --- Section 80G / 80GGC (Donations) ---
        {
            InvestmentType.CharityDonation100Percent,
            [
                new("DoneeName", "Name of Donee/Charity", "string", true),
                new(
                    "DoneePan",
                    "PAN of Donee",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format")
            ]
        },
        {
            InvestmentType.CharityDonation50Percent,
            [
                new("DoneeName", "Name of Donee/Charity", "string", true),
                new(
                    "DoneePan",
                    "PAN of Donee",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format")
            ]
        },
        {
            InvestmentType.DonationForPoliticalParty,
            [
                new("DoneeName", "Name of Political Party", "string", true),
                new(
                    "DoneePan",
                    "PAN of Party",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format")
            ]
        },

        // --- Section 80TTA / 80TTB (Interest) ---
        {
            InvestmentType.SavingsAccountInterest,
            [
                new("BankName", "Name of Bank", "string", true),
                new("AccountNumber", "Account Number", "string", true)
            ]
        },
        {
            InvestmentType.DepositInterestSenior,
            [
                new("BankName", "Name of Bank", "string", true),
                new("AccountNumber", "Account Number", "string", true)
            ]
        },

        // --- Section 80CCH (Agnipath Scheme) ---
        {
            InvestmentType.AgniveerCorpusFund,
            [new("PranNumber", "PRAN / Account Number", "string", true)]
        },

        // --- Section 80CCD(1B) (NPS Tier 1) ---
        {
            InvestmentType.NpsTier1,
            [
                new("PranNumber", "PRAN Number", "string", true)
            ]
        },

        // --- Section 80GG (House Rent) ---
        {
            InvestmentType.HouseRent80GG,
            [
                new("MonthsClaimed", "Number of Months Claimed", "number", true),
                new("Form10BaAck", "Form 10BA Acknowledgment No.", "string", true),
                new(
                    "LandlordPan",
                    "Landlord PAN",
                    "string",
                    false,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format")
            ]
        },

        // --- Section 80GGA (Scientific & Rural Donations) ---
        {
            InvestmentType.ScientificResearchDonation,
            [
                new("DoneeName", "Donee Name", "string", true),
                new(
                    "DoneePan",
                    "Donee PAN",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("ApprovalNotificationNumber", "Approval Notification No.", "string", false)
            ]
        },
        {
            InvestmentType.RuralDevelopmentDonation,
            [
                new("DoneeName", "Donee Name", "string", true),
                new(
                    "DoneePan",
                    "Donee PAN",
                    "string",
                    true,
                    RegexPatterns.PanNumber,
                    "Invalid PAN format"),
                new("ApprovalNotificationNumber", "Approval Notification No.", "string", false)
            ]
        },

        // --- Section 89(1) (Arrears Relief) ---
        {
            InvestmentType.ReliefUnderSection89,
            [
                new("Form10EAck", "Form 10E Acknowledgment No.", "string", true)
            ]
        }
    };

    public static SectionCategory GetSection(InvestmentType type)
        => type switch
        {
            InvestmentType.Lic or InvestmentType.Ppf or InvestmentType.Ulip or InvestmentType.MutualFund
                => SectionCategory.Section80C,
            InvestmentType.MediclaimSelf or
                InvestmentType.MediclaimSelfSenior or
                InvestmentType.MediclaimSelfParents or
                InvestmentType.MediclaimSelfParentsSenior or
                InvestmentType.PreventiveHealthCheckup or
                InvestmentType.PreventiveHealthCheckupParents or
                InvestmentType.MedicalBillsSelfSenior or
                InvestmentType.MedicalBillsParentSenior
                => SectionCategory.Section80D,
            InvestmentType.TreatDisability or InvestmentType.TreatDisabilitySevere => SectionCategory.Section80Dd,
            InvestmentType.MedicalExp or InvestmentType.MedicalExpSenior or InvestmentType.MedicalExpSuperSenior
                => SectionCategory.Section80Ddb,
            InvestmentType.DonationForPoliticalParty => SectionCategory.Section80Ggc,
            InvestmentType.HomeLoanInterestSelfOccupied or InvestmentType.HomeLoanInterestLetOut
                => SectionCategory.Section24b,
            InvestmentType.AgniveerCorpusFund => SectionCategory.Section80Cch,
            InvestmentType.HigherEducationLoanInterest or
                InvestmentType.FirstHomeLoanInterest or
                InvestmentType.AffordableHousingLoanInterest or
                InvestmentType.ElectricVehicleLoanInterest
                => SectionCategory.Section80E_EE_EEA_EEB,
            InvestmentType.CharityDonation100Percent or InvestmentType.CharityDonation50Percent
                => SectionCategory.Section80G,
            InvestmentType.SavingsAccountInterest or InvestmentType.DepositInterestSenior
                => SectionCategory.Section80Tta_Ttb,
            InvestmentType.SelfDisability or InvestmentType.SelfDisabilitySevere => SectionCategory.Section80U,
            InvestmentType.NpsTier1 => SectionCategory.Section80Ccd1b,
            InvestmentType.HouseRent80GG => SectionCategory.Section80Gg,
            InvestmentType.RentReceiptsForHra => SectionCategory.Section10_13A,
            InvestmentType.ScientificResearchDonation or InvestmentType.RuralDevelopmentDonation
                => SectionCategory.Section80Gga,
            InvestmentType.ReliefUnderSection89 => SectionCategory.Section89,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

    public static List<TaxFieldDefinition> GetRequirements(InvestmentType type)
        => Requirements.GetValueOrDefault(type, []);
}