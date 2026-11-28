using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum EarningType
{
    [Display(
        Name = "Basic Salary",
        Description = "Foundational taxable salary component of the compensation structure")]
    Basic,

    [Display(
        Name = "House Rent Allowance (HRA)",
        Description = "Housing rent assistance eligible for tax exemption under Section 10(13A)")]
    Hra,

    [Display(
        Name = "Dearness Allowance (DA)",
        Description = "Cost-of-living adjustment allowance aligned with inflation indices")]
    Dearness,

    [Display(
        Name = "Retaining Allowance",
        Description = "Remuneration paid to retain seasonal employees during non-operating periods")]
    Retaining,

    [Display(
        Name = "Conveyance Allowance",
        Description = "Allowance covering transit expenses between residence and workplace")]
    Conveyance,

    [Display(Name = "Bonus", Description = "Statutory or discretionary incentive payment")]
    Bonus,

    [Display(Name = "Commission", Description = "Sales or revenue commission compensation")]
    Commission,

    [Display(
        Name = "Children Education Allowance",
        Description = "Allowance for children's educational schooling under Section 10(14)")]
    ChildrenEducation,

    [Display(
        Name = "Hostel Expenditure Allowance",
        Description = "Allowance for dependent children's hostel boarding costs under Section 10(14)")]
    HostelExp,

    [Display(Name = "Transport Allowance", Description = "Commute and transportation allowance for employees")]
    Transport,

    [Display(
        Name = "Helper Allowance",
        Description = "Allowance granted to engage an assistant for discharge of official duties")]
    Helper,

    [Display(Name = "Travel Allowance", Description = "Allowance for travel expenses incurred during official tours")]
    Travel,

    [Display(
        Name = "Uniform Allowance",
        Description = "Allowance for the purchase and upkeep of mandatory official attire")]
    Uniform,

    [Display(
        Name = "Daily Allowance",
        Description = "Per diem allowance to meet daily costs during absence from normal duty station")]
    Daily,

    [Display(
        Name = "City Compensatory Allowance (CCA)",
        Description = "Allowance compensating for high living costs in tier-1 urban metropolitan centers")]
    CityCompensatory,

    [Display(Name = "Overtime Pay", Description = "Remuneration for work performed beyond standard shift hours")]
    Overtime,

    [Display(
        Name = "Telephone Allowance",
        Description = "Allowance covering telephone and mobile communication expenses")]
    Telephone,

    [Display(
        Name = "Fixed Medical Allowance",
        Description = "Fixed taxable allowance to defray ongoing personal medical expenses")]
    FixedMedical,

    [Display(
        Name = "Project Allowance",
        Description = "Special allowance allocated for duration of specific project assignment")]
    Project,

    [Display(Name = "Food Allowance", Description = "Cash meal allowance provided for daily nourishment")]
    Food,

    [Display(Name = "Holiday Pay", Description = "Special pay rate for shifts logged on scheduled public holidays")]
    Holiday,

    [Display(
        Name = "Entertainment Allowance",
        Description = "Allowance provided to meet client hospitality and entertainment expenses")]
    Entertainment,

    [Display(
        Name = "Food Coupons",
        Description = "Prepaid meal vouchers or electronic cards tax-exempt under perquisite limits")]
    FoodCoupon,

    [Display(
        Name = "Gift Coupon / Voucher",
        Description = "Festival or annual gift tokens tax-exempt up to ₹5,000 under Section 17(2)")]
    GiftCoupon,

    [Display(
        Name = "Research & Academic Allowance",
        Description = "Allowance granted to encourage academic research and higher education")]
    ResearchAllowance,

    [Display(
        Name = "Books & Periodicals Allowance",
        Description = "Allowance for purchasing professional books, newspapers, and technical periodicals")]
    BooksPeriodicAllowance,

    [Display(Name = "Shift Allowance", Description = "Supplemental allowance for night, rotating, or off-hour shifts")]
    ShiftAllowance,

    [Display(
        Name = "Fuel & Mileage Allowance",
        Description = "Allowance for vehicle fuel and transit costs incurred for official duties")]
    FuelAllowance,

    [Display(Name = "Driver Allowance", Description = "Allowance for chauffeur or driver wages for official commuting")]
    DriverAllowance,

    [Display(
        Name = "Leave Travel Allowance (LTA)",
        Description = "Assistance for domestic vacation travel exempt under Section 10(5)")]
    Lta,

    [Display(Name = "Vehicle Allowance", Description = "Allowance towards vehicle depreciation and personal upkeep")]
    VehicleAllowance,

    [Display(
        Name = "Telephone & Internet Allowance",
        Description = "Allowance for business mobile calls and broadband internet connectivity")]
    TelephoneInternet,

    [Display(
        Name = "Special / Fixed Allowance",
        Description = "Balancing cash allowance used to adjust overall target CTC")]
    Fixed,

    [Display(Name = "Leave Encashment", Description = "Lump-sum encashment of accumulated unutilized earned leave")]
    LeaveEncashment,

    [Display(Name = "Notice Pay", Description = "Salary paid in lieu of statutory or contractual notice period")]
    Notice,

    [Display(Name = "Salary Arrears", Description = "Retroactive salary adjustment from past backdated revisions")]
    Arrears,

    [Display(Name = "Custom Earning", Description = "Organization-specific custom earnings component")]
    Custom
}

public enum ComponentValueType
{
    [Display(Name = "Percentage", Description = "Calculated as a percentage of another component or total CTC")]
    Percentage,

    [Display(Name = "Flat Amount", Description = "Specified as a static currency figure per pay cycle")]
    FlatAmount
}

public enum EpfInclusionType
{
    [Display(Name = "Always Consider", Description = "Always include full component value in EPF wage computations")]
    AlwaysConsider,

    [Display(
        Name = "Consider With Restricted Limit",
        Description = "Include component in EPF wage calculation capped at statutory ₹15,000 ceiling")]
    ConsiderWithRestrictedLimit,

    [Display(
        Name = "Not Considered",
        Description = "Exclude component completely from EPF statutory wage calculations")]
    NotConsidered
}

public enum ReimbursementType
{
    [Display(
        Name = "Medical Reimbursement",
        Description = "Reimbursement of employee or family medical treatments upon bill submission")]
    MedicalReimbursement,

    [Display(
        Name = "Club Membership Reimbursement",
        Description = "Reimbursement of business or sports club subscriptions")]
    ClubReimbursement,

    [Display(
        Name = "Entertainment Reimbursement",
        Description = "Reimbursement of hospitality expenses incurred on official clients")]
    EntertainmentReimbursement,

    [Display(
        Name = "Gadget & Equipment Reimbursement",
        Description = "Reimbursement for procurement of mobile devices, laptops, and peripheral hardware")]
    GadgetReimbursement,

    [Display(
        Name = "Books & Periodicals Reimbursement",
        Description = "Reimbursement for professional publications and journals")]
    BooksAndPeriodicReimbursement,

    [Display(
        Name = "Business Development Reimbursement",
        Description = "Reimbursement of sales promotion and marketing expenditure")]
    BusinessDevelopmentExpenseReimbursement,

    [Display(
        Name = "Helper Reimbursement",
        Description = "Reimbursement of expenses incurred on hiring an assistant for work duties")]
    HelperReimbursement,

    [Display(
        Name = "Children Education Reimbursement",
        Description = "Reimbursement of school tuition fees for dependent children")]
    ChildrenEducationReimbursement,

    [Display(
        Name = "Hostel Expenditure Reimbursement",
        Description = "Reimbursement of hostel accommodation costs for dependent children")]
    HostelExpenditureReimbursement,

    [Display(
        Name = "Research & Training Reimbursement",
        Description = "Reimbursement for academic courses, certifications, and research materials")]
    ResearchReimbursement,

    [Display(
        Name = "Uniform Reimbursement",
        Description = "Reimbursement of expenses incurred for work uniform and protective equipment")]
    UniformReimbursement,

    [Display(
        Name = "Internet & Broadband Reimbursement",
        Description = "Reimbursement of monthly broadband and mobile data invoices")]
    InternetReimbursement,

    [Display(
        Name = "Fuel Reimbursement",
        Description = "Reimbursement of vehicle fuel expenses against actual receipts")]
    FuelReimbursement,

    [Display(
        Name = "Driver Salary Reimbursement",
        Description = "Reimbursement of salary paid to personal chauffeur against receipts")]
    DriverReimbursement,

    [Display(
        Name = "Vehicle Maintenance Reimbursement",
        Description = "Reimbursement of vehicle repair, servicing, and tire replacement costs")]
    VehicleMaintenanceReimbursement,

    [Display(
        Name = "LTA Reimbursement",
        Description = "Reimbursement for domestic vacation transit under Section 10(5)")]
    LtaReimbursement,

    [Display(Name = "Custom Reimbursement", Description = "Organization-specific reimbursement category")]
    Custom
}

public enum CarryForwardOption
{
    [Display(Name = "Monthly Expiry", Description = "Unclaimed limit lapses at the end of every calendar month")]
    Monthly,

    [Display(Name = "Year-End Carry Forward", Description = "Unclaimed balance carries forward until fiscal year end")]
    YearEnd
}

public enum BenefitPlan
{
    [Display(
        Name = "Voluntary Provident Fund (VPF)",
        Description = "Additional voluntary employee PF contribution beyond statutory 12%")]
    Vpf,

    [Display(
        Name = "National Pension System (NPS)",
        Description = "Employer contribution to NPS under Section 80CCD(2)")]
    Nps,

    [Display(Name = "Non-Taxable Perquisite", Description = "Custom tax-exempt employee benefit plan")]
    OtherNonTaxableBenefit
}

public enum BenefitCategory
{
    [Display(
        Name = "Employees' Provident Fund",
        Description = "Provident fund and voluntary retirement savings schemes")]
    Epf,

    [Display(
        Name = "National Pension System",
        Description = "Tier-1 corporate pension plans under PFRDA regulatory framework")]
    Nps,

    [Display(
        Name = "Other Non-Taxable Benefit",
        Description = "Fringe benefits and tax-free perquisites under Indian tax regulations")]
    OtherNonTaxableBenefit
}

public enum TaxExemptionSubType
{
    [Display(
        Name = "VPF (Section 80C)",
        Description = "Voluntary Provident Fund deduction eligible under Section 80C limit")]
    Vpf,

    [Display(
        Name = "NPS (Section 80CCD(2))",
        Description = "Employer contribution to NPS exempt under Section 80CCD(2)")]
    Nps,

    [Display(Name = "None", Description = "No specific statutory tax exemption applies")]
    None
}

public enum TaxExemptSection
{
    [Display(Name = "Section 80C", Description = "Tax deduction up to ₹1,50,000 for specified investments and savings")]
    Section80C,

    [Display(Name = "Section 80CCD(2)", Description = "Tax deduction for employer contribution to NPS")]
    Section80Ccd2,

    [Display(Name = "None", Description = "No tax exemption section applicable")]
    None
}

public enum DeductionType
{
    [Display(
        Name = "Notice Shortfall Recovery",
        Description = "Recovery of pay for unserved notice period days upon resignation")]
    Notice,

    [Display(Name = "Custom Deduction", Description = "Organization-defined recurring or ad-hoc deduction")]
    Custom
}

public enum StatutoryDeductionCycle
{
    [Display(Name = "Monthly", Description = "Remitted every calendar month")]
    Monthly,

    [Display(Name = "Half-Yearly", Description = "Remitted twice a year (semi-annually)")]
    HalfYearly,

    [Display(Name = "Yearly", Description = "Remitted once per financial year")]
    Yearly
}

public enum TaxDeductorType
{
    [Display(Name = "Employee", Description = "Tax deducted from salaried employee under Section 192")]
    Employee,

    [Display(
        Name = "Non-Employee / Contractor",
        Description = "Tax deducted from independent contractor or vendor under Section 194J/194C")]
    NonEmployee
}

public enum PayScheduleType
{
    [Display(Name = "Monthly Pay Schedule", Description = "Payroll calculated and disbursed once each calendar month")]
    Monthly
}

public enum PayDayType
{
    [Display(Name = "End of the Month", Description = "Salaries disbursed on the final day of the calendar month")]
    EndOfTheMonth,

    [Display(Name = "Custom Day", Description = "Salaries disbursed on a designated recurring day of the month")]
    CustomDay
}

public enum WorkingDaysCalculationType
{
    [Display(
        Name = "Actual Days in Month",
        Description = "Total days based on the exact calendar month length (28 to 31)")]
    ActualDaysInAMonth,

    [Display(
        Name = "Fixed Working Days per Month",
        Description = "Predetermined uniform count of working days (e.g. 26 or 30 days)")]
    FixedWorkingDaysPerMonth
}

public enum RevisionStatus
{
    [Display(
        Name = "Pending Approval",
        Description = "Revision drafted and awaiting approval from authorized reviewer")]
    Pending,

    [Display(Name = "Approved", Description = "Revision approved and scheduled for execution in payroll")]
    Approved,

    [Display(Name = "Rejected", Description = "Revision proposal was declined")]
    Rejected,

    [Display(Name = "Incomplete", Description = "Revision draft incomplete or missing mandatory component amounts")]
    Incomplete
}

public enum FbpDeclarationStatus
{
    [Display(Name = "Draft", Description = "Flexible Benefit Plan declaration is being drafted by employee")]
    Draft,

    [Display(Name = "Submitted", Description = "Flexible Benefit Plan declaration submitted for payroll verification")]
    Submitted,

    [Display(
        Name = "Approved",
        Description = "Flexible Benefit Plan declaration verified and active for the fiscal year")]
    Approved,

    [Display(Name = "Rejected", Description = "Flexible Benefit Plan declaration rejected due to validation errors")]
    Rejected
}

public enum InvestmentDeclarationStatus
{
    [Display(Name = "Pending Verification", Description = "Declaration submitted and waiting for finance review")]
    Pending,

    [Display(Name = "Reviewed", Description = "Declaration documents and investment amounts reviewed by finance")]
    Reviewed,

    [Display(Name = "Yet to be Confirmed", Description = "Awaiting employee sign-off on confirmed deductible values")]
    YetToBeConfirmed,

    [Display(Name = "Submitted", Description = "Declaration finalized and locked for financial year TDS calculations")]
    Submitted
}

public enum SectionCategory
{
    [Display(Name = "Section 80C", Description = "Investments in PF, PPF, LIC, ELSS, tuition fees (up to ₹1,50,000)")]
    Section80C,

    [Display(Name = "Section 80D", Description = "Medical insurance premiums and preventive health check-up expenses")]
    Section80D,

    [Display(
        Name = "Section 80DD",
        Description = "Maintenance and medical treatment of dependent person with disability")]
    Section80Dd,

    [Display(Name = "Section 80DDB", Description = "Medical expenditure on treatment of specified critical diseases")]
    Section80Ddb,

    [Display(Name = "Section 80GGC", Description = "Voluntary contributions made to registered political parties")]
    Section80Ggc,

    [Display(
        Name = "Section 24(b)",
        Description = "Interest payable on borrowed capital for residential housing property")]
    Section24b,

    [Display(
        Name = "Section 80CCH",
        Description = "Contributions by individuals to the Agnipath scheme (Agniveer Corpus Fund)")]
    Section80Cch,

    [Display(
        Name = "Section 80E/EE/EEA/EEB",
        Description = "Interest deductions on education, first-time home, and EV loans")]
    Section80E_EE_EEA_EEB,

    [Display(Name = "Section 80G", Description = "Donations to approved charitable funds and relief organizations")]
    Section80G,

    [Display(
        Name = "Section 80TTA/80TTB",
        Description = "Interest income on savings accounts and senior citizen fixed deposits")]
    Section80Tta_Ttb,

    [Display(Name = "Section 80U", Description = "Income deduction for taxpayer certified with personal disability")]
    Section80U,

    [Display(
        Name = "Section 80CCD(1B)",
        Description = "Voluntary contribution to National Pension System Tier 1 (up to ₹50,000)")]
    Section80Ccd1b,

    [Display(Name = "Section 80GG", Description = "Deduction for residential house rent paid when HRA is not received")]
    Section80Gg,

    [Display(
        Name = "Section 80GGA",
        Description = "Donations towards scientific research or rural development entities")]
    Section80Gga,

    [Display(Name = "Section 89", Description = "Tax relief on salary arrears or advance pay received via Form 10E")]
    Section89,

    [Display(Name = "Section 10(13A)", Description = "House rent allowance exemption")]
    Section10_13A
}

public enum InvestmentType
{
    // 80C
    [Display(
        Name = "LIC Premium",
        Description = "Life insurance premium paid for self, spouse, or children under Section 80C")]
    Lic,

    [Display(
        Name = "Public Provident Fund (PPF)",
        Description = "Statutory deposit into Public Provident Fund account under Section 80C")]
    Ppf,

    [Display(
        Name = "Unit Linked Insurance Plan (ULIP)",
        Description = "Contribution to eligible Unit Linked Insurance Plans under Section 80C")]
    Ulip,

    [Display(
        Name = "ELSS Mutual Funds",
        Description = "Investment in Equity Linked Savings Schemes with 3-year lock-in under Section 80C")]
    MutualFund,

    // 80D
    [Display(
        Name = "Mediclaim - Self / Family",
        Description = "Health insurance premium for self, spouse, and dependent children under Section 80D")]
    MediclaimSelf,

    [Display(
        Name = "Mediclaim - Self (Senior Citizen)",
        Description = "Health insurance premium for self if aged 60 or above under Section 80D")]
    MediclaimSelfSenior,

    [Display(Name = "Mediclaim - Parents", Description = "Health insurance premium paid for parents under Section 80D")]
    MediclaimSelfParents,

    [Display(
        Name = "Mediclaim - Parents (Senior Citizen)",
        Description = "Health insurance premium paid for parents aged 60 or above under Section 80D")]
    MediclaimSelfParentsSenior,

    [Display(
        Name = "Preventive Health Check-up - Self",
        Description = "Preventive health screening expenses for self and family under Section 80D")]
    PreventiveHealthCheckup,

    [Display(
        Name = "Preventive Health Check-up - Parents",
        Description = "Preventive health screening expenses for parents under Section 80D")]
    PreventiveHealthCheckupParents,

    [Display(
        Name = "Medical Bills - Self (Senior Citizen)",
        Description = "Medical expenditure on senior citizen self with no mediclaim coverage under Section 80D")]
    MedicalBillsSelfSenior,

    [Display(
        Name = "Medical Bills - Parents (Senior Citizen)",
        Description = "Medical expenditure on senior citizen parents with no mediclaim coverage under Section 80D")]
    MedicalBillsParentSenior,

    // 80DD / 80DDB
    [Display(
        Name = "Dependent Disability Treatment",
        Description = "Medical care and rehabilitation for dependent with disability under Section 80DD")]
    TreatDisability,

    [Display(
        Name = "Dependent Severe Disability Treatment",
        Description = "Medical care for dependent with severe disability (80%+) under Section 80DD")]
    TreatDisabilitySevere,

    [Display(
        Name = "Specified Disease Treatment",
        Description = "Medical treatment expenditure for specified terminal/critical diseases under Section 80DDB")]
    MedicalExp,

    [Display(
        Name = "Specified Disease Treatment (Senior)",
        Description = "Medical treatment for specified diseases for senior citizens under Section 80DDB")]
    MedicalExpSenior,

    [Display(
        Name = "Specified Disease Treatment (Super Senior)",
        Description = "Medical treatment for specified diseases for super senior citizens under Section 80DDB")]
    MedicalExpSuperSenior,

    // 80GGC
    [Display(
        Name = "Donation to Political Party",
        Description = "Non-cash donation to registered political party or electoral trust under Section 80GGC")]
    DonationForPoliticalParty,

    // 24(b)
    [Display(
        Name = "Home Loan Interest - Self Occupied",
        Description = "Interest on housing loan for self-occupied property capped at ₹2,00,000 under Section 24(b)")]
    HomeLoanInterestSelfOccupied,

    [Display(
        Name = "Home Loan Interest - Let Out",
        Description = "Interest on housing loan for rented or let-out property under Section 24(b)")]
    HomeLoanInterestLetOut,

    // 80CCH
    [Display(
        Name = "Agniveer Corpus Fund",
        Description = "Individual contribution to the Agnipath scheme under Section 80CCH")]
    AgniveerCorpusFund,

    // 80E / EE / EEA / EEB
    [Display(
        Name = "Higher Education Loan Interest",
        Description = "Interest paid on loan taken for higher education of self or dependents under Section 80E")]
    HigherEducationLoanInterest,

    [Display(
        Name = "First Home Loan Interest (80EE)",
        Description = "Additional home loan interest deduction up to ₹50,000 under Section 80EE")]
    FirstHomeLoanInterest,

    [Display(
        Name = "Affordable Housing Loan Interest (80EEA)",
        Description = "Additional home loan interest deduction up to ₹1,50,000 under Section 80EEA")]
    AffordableHousingLoanInterest,

    [Display(
        Name = "Electric Vehicle Loan Interest (80EEB)",
        Description = "Interest on loan for electric vehicle purchase up to ₹1,50,000 under Section 80EEB")]
    ElectricVehicleLoanInterest,

    // 80G
    [Display(
        Name = "Charity Donation (100% Exemption)",
        Description = "Donations to eligible government funds with 100% tax deduction under Section 80G")]
    CharityDonation100Percent,

    [Display(
        Name = "Charity Donation (50% Exemption)",
        Description = "Donations to approved charitable institutions with 50% deduction under Section 80G")]
    CharityDonation50Percent,

    // 80TTA / TTB
    [Display(
        Name = "Savings Account Interest (80TTA)",
        Description = "Interest income on savings accounts up to ₹10,000 under Section 80TTA")]
    SavingsAccountInterest,

    [Display(
        Name = "Bank Deposit Interest - Senior (80TTB)",
        Description = "Interest income on deposits for senior citizens up to ₹50,000 under Section 80TTB")]
    DepositInterestSenior,

    // 80U
    [Display(
        Name = "Self Disability",
        Description = "Fixed deduction of ₹75,000 for taxpayer with certified physical disability under Section 80U")]
    SelfDisability,

    [Display(
        Name = "Self Severe Disability",
        Description = "Fixed deduction of ₹1,25,000 for taxpayer with severe certified disability under Section 80U")]
    SelfDisabilitySevere,

    // 80CCD(1B)
    [Display(
        Name = "NPS Tier 1",
        Description = "Voluntary individual contribution to NPS Tier 1 up to ₹50,000 under Section 80CCD(1B)")]
    NpsTier1,

    // 80GG
    [Display(
        Name = "House Rent (80GG)",
        Description = "Deduction for rent paid when not receiving HRA in salary structure under Section 80GG")]
    HouseRent80GG,

    [Display(
        Name = "Rent Receipts for HRA",
        Description = "Rent receipts submitted to claim HRA exemption under Section 10(13A)")]
    RentReceiptsForHra,

    // 80GGA
    [Display(
        Name = "Scientific Research Donation",
        Description = "Donation for scientific research approved under Section 80GGA")]
    ScientificResearchDonation,

    [Display(
        Name = "Rural Development Donation",
        Description = "Donation to approved rural development associations under Section 80GGA")]
    RuralDevelopmentDonation,

    // 89(1)
    [Display(
        Name = "Relief Under Section 89",
        Description = "Tax relief calculated via Form 10E on backdated arrears or advance pay")]
    ReliefUnderSection89
}

public enum PayrollRunType
{
    [Display(Name = "Regular Payroll Run", Description = "Standard recurring monthly payroll processing cycle")]
    Regular,

    [Display(Name = "Off-Cycle Payroll Run", Description = "Ad-hoc supplementary pay run outside the monthly schedule")]
    OffCycle,

    [Display(
        Name = "Full & Final Settlement (FnF)",
        Description = "Final exit settlement run calculating gratuity, notice recovery, and leave encashment")]
    FullAndFinalSettlement
}

public enum PayslipLineItemType
{
    [Display(Name = "Earning", Description = "Positive remuneration component increasing gross earnings")]
    Earning,

    [Display(Name = "Deduction", Description = "Withholding or voluntary deduction reducing net salary")]
    Deduction,

    [Display(Name = "Reimbursement", Description = "Tax-free claim payout reimbursed directly in net pay")]
    Reimbursement,

    [Display(Name = "Benefit", Description = "Employer-funded non-taxable benefit or perk")]
    Benefit,

    [Display(Name = "Income Tax (TDS)", Description = "Withholding income tax deducted under Section 192")]
    Tax,

    [Display(
        Name = "Statutory Deduction",
        Description = "Mandatory statutory compliance withholding (EPF, ESI, PT, LWF)")]
    Statutory
}

public enum ComponentStatus
{
    [Display(Name = "Active", Description = "Component is active and available for assignment")]
    Active,

    [Display(Name = "Inactive", Description = "Component is disabled and excluded from calculations")]
    Inactive
}

public enum TaxRegime
{
    [Display(
        Name = "New Tax Regime (AY 2026-27)",
        Description =
            "Default concessional slab structure with higher rebate under Section 87A and standard deduction")]
    India_New_2026,

    [Display(
        Name = "Old Tax Regime",
        Description = "Traditional tax structure permitting Chapter VI-A deductions and HRA exemptions")]
    India_Old_2026
}