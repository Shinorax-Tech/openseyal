using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Seyal.Domain.Enums;

/// <summary>ISO 4217 currency and funds codes. Provider support is validated separately.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CurrencyCode>))]
public enum CurrencyCode
{
    [Display(Name = "UAE Dirham", Description = "ISO 4217 code AED.")]
    AED = 1,

    [Display(Name = "Afghani", Description = "ISO 4217 code AFN.")]
    AFN = 2,

    [Display(Name = "Lek", Description = "ISO 4217 code ALL.")]
    ALL = 3,

    [Display(Name = "Armenian Dram", Description = "ISO 4217 code AMD.")]
    AMD = 4,

    [Display(Name = "Kwanza", Description = "ISO 4217 code AOA.")]
    AOA = 5,

    [Display(Name = "Argentine Peso", Description = "ISO 4217 code ARS.")]
    ARS = 6,

    [Display(Name = "Australian Dollar", Description = "ISO 4217 code AUD.")]
    AUD = 7,

    [Display(Name = "Aruban Florin", Description = "ISO 4217 code AWG.")]
    AWG = 8,

    [Display(Name = "Azerbaijan Manat", Description = "ISO 4217 code AZN.")]
    AZN = 9,

    [Display(Name = "Convertible Mark", Description = "ISO 4217 code BAM.")]
    BAM = 10,

    [Display(Name = "Barbados Dollar", Description = "ISO 4217 code BBD.")]
    BBD = 11,

    [Display(Name = "Taka", Description = "ISO 4217 code BDT.")]
    BDT = 12,

    [Display(Name = "Bahraini Dinar", Description = "ISO 4217 code BHD.")]
    BHD = 13,

    [Display(Name = "Burundi Franc", Description = "ISO 4217 code BIF.")]
    BIF = 14,

    [Display(Name = "Bermudian Dollar", Description = "ISO 4217 code BMD.")]
    BMD = 15,

    [Display(Name = "Brunei Dollar", Description = "ISO 4217 code BND.")]
    BND = 16,

    [Display(Name = "Boliviano", Description = "ISO 4217 code BOB.")]
    BOB = 17,

    [Display(Name = "Mvdol", Description = "ISO 4217 code BOV.")]
    BOV = 18,

    [Display(Name = "Brazilian Real", Description = "ISO 4217 code BRL.")]
    BRL = 19,

    [Display(Name = "Bahamian Dollar", Description = "ISO 4217 code BSD.")]
    BSD = 20,

    [Display(Name = "Ngultrum", Description = "ISO 4217 code BTN.")]
    BTN = 21,

    [Display(Name = "Pula", Description = "ISO 4217 code BWP.")]
    BWP = 22,

    [Display(Name = "Belarusian Ruble", Description = "ISO 4217 code BYN.")]
    BYN = 23,

    [Display(Name = "Belize Dollar", Description = "ISO 4217 code BZD.")]
    BZD = 24,

    [Display(Name = "Canadian Dollar", Description = "ISO 4217 code CAD.")]
    CAD = 25,

    [Display(Name = "Congolese Franc", Description = "ISO 4217 code CDF.")]
    CDF = 26,

    [Display(Name = "WIR Euro", Description = "ISO 4217 code CHE.")]
    CHE = 27,

    [Display(Name = "Swiss Franc", Description = "ISO 4217 code CHF.")]
    CHF = 28,

    [Display(Name = "WIR Franc", Description = "ISO 4217 code CHW.")]
    CHW = 29,

    [Display(Name = "Unidad de Fomento", Description = "ISO 4217 code CLF.")]
    CLF = 30,

    [Display(Name = "Chilean Peso", Description = "ISO 4217 code CLP.")]
    CLP = 31,

    [Display(Name = "Yuan Renminbi", Description = "ISO 4217 code CNY.")]
    CNY = 32,

    [Display(Name = "Colombian Peso", Description = "ISO 4217 code COP.")]
    COP = 33,

    [Display(Name = "Unidad de Valor Real", Description = "ISO 4217 code COU.")]
    COU = 34,

    [Display(Name = "Costa Rican Colon", Description = "ISO 4217 code CRC.")]
    CRC = 35,

    [Display(Name = "Cuban Peso", Description = "ISO 4217 code CUP.")]
    CUP = 36,

    [Display(Name = "Cabo Verde Escudo", Description = "ISO 4217 code CVE.")]
    CVE = 37,

    [Display(Name = "Czech Koruna", Description = "ISO 4217 code CZK.")]
    CZK = 38,

    [Display(Name = "Djibouti Franc", Description = "ISO 4217 code DJF.")]
    DJF = 39,

    [Display(Name = "Danish Krone", Description = "ISO 4217 code DKK.")]
    DKK = 40,

    [Display(Name = "Dominican Peso", Description = "ISO 4217 code DOP.")]
    DOP = 41,

    [Display(Name = "Algerian Dinar", Description = "ISO 4217 code DZD.")]
    DZD = 42,

    [Display(Name = "Egyptian Pound", Description = "ISO 4217 code EGP.")]
    EGP = 43,

    [Display(Name = "Nakfa", Description = "ISO 4217 code ERN.")]
    ERN = 44,

    [Display(Name = "Ethiopian Birr", Description = "ISO 4217 code ETB.")]
    ETB = 45,

    [Display(Name = "Euro", Description = "ISO 4217 code EUR.")]
    EUR = 46,

    [Display(Name = "Fiji Dollar", Description = "ISO 4217 code FJD.")]
    FJD = 47,

    [Display(Name = "Falkland Islands Pound", Description = "ISO 4217 code FKP.")]
    FKP = 48,

    [Display(Name = "Pound Sterling", Description = "ISO 4217 code GBP.")]
    GBP = 49,

    [Display(Name = "Lari", Description = "ISO 4217 code GEL.")]
    GEL = 50,

    [Display(Name = "Ghana Cedi", Description = "ISO 4217 code GHS.")]
    GHS = 51,

    [Display(Name = "Gibraltar Pound", Description = "ISO 4217 code GIP.")]
    GIP = 52,

    [Display(Name = "Dalasi", Description = "ISO 4217 code GMD.")]
    GMD = 53,

    [Display(Name = "Guinean Franc", Description = "ISO 4217 code GNF.")]
    GNF = 54,

    [Display(Name = "Quetzal", Description = "ISO 4217 code GTQ.")]
    GTQ = 55,

    [Display(Name = "Guyana Dollar", Description = "ISO 4217 code GYD.")]
    GYD = 56,

    [Display(Name = "Hong Kong Dollar", Description = "ISO 4217 code HKD.")]
    HKD = 57,

    [Display(Name = "Lempira", Description = "ISO 4217 code HNL.")]
    HNL = 58,

    [Display(Name = "Gourde", Description = "ISO 4217 code HTG.")]
    HTG = 59,

    [Display(Name = "Forint", Description = "ISO 4217 code HUF.")]
    HUF = 60,

    [Display(Name = "Rupiah", Description = "ISO 4217 code IDR.")]
    IDR = 61,

    [Display(Name = "New Israeli Sheqel", Description = "ISO 4217 code ILS.")]
    ILS = 62,

    [Display(Name = "Indian Rupee", Description = "ISO 4217 code INR.")]
    INR = 63,

    [Display(Name = "Iraqi Dinar", Description = "ISO 4217 code IQD.")]
    IQD = 64,

    [Display(Name = "Iranian Rial", Description = "ISO 4217 code IRR.")]
    IRR = 65,

    [Display(Name = "Iceland Krona", Description = "ISO 4217 code ISK.")]
    ISK = 66,

    [Display(Name = "Jamaican Dollar", Description = "ISO 4217 code JMD.")]
    JMD = 67,

    [Display(Name = "Jordanian Dinar", Description = "ISO 4217 code JOD.")]
    JOD = 68,

    [Display(Name = "Yen", Description = "ISO 4217 code JPY.")]
    JPY = 69,

    [Display(Name = "Kenyan Shilling", Description = "ISO 4217 code KES.")]
    KES = 70,

    [Display(Name = "Som", Description = "ISO 4217 code KGS.")]
    KGS = 71,

    [Display(Name = "Riel", Description = "ISO 4217 code KHR.")]
    KHR = 72,

    [Display(Name = "Comorian Franc ", Description = "ISO 4217 code KMF.")]
    KMF = 73,

    [Display(Name = "North Korean Won", Description = "ISO 4217 code KPW.")]
    KPW = 74,

    [Display(Name = "Won", Description = "ISO 4217 code KRW.")]
    KRW = 75,

    [Display(Name = "Kuwaiti Dinar", Description = "ISO 4217 code KWD.")]
    KWD = 76,

    [Display(Name = "Cayman Islands Dollar", Description = "ISO 4217 code KYD.")]
    KYD = 77,

    [Display(Name = "Tenge", Description = "ISO 4217 code KZT.")]
    KZT = 78,

    [Display(Name = "Lao Kip", Description = "ISO 4217 code LAK.")]
    LAK = 79,

    [Display(Name = "Lebanese Pound", Description = "ISO 4217 code LBP.")]
    LBP = 80,

    [Display(Name = "Sri Lanka Rupee", Description = "ISO 4217 code LKR.")]
    LKR = 81,

    [Display(Name = "Liberian Dollar", Description = "ISO 4217 code LRD.")]
    LRD = 82,

    [Display(Name = "Loti", Description = "ISO 4217 code LSL.")]
    LSL = 83,

    [Display(Name = "Libyan Dinar", Description = "ISO 4217 code LYD.")]
    LYD = 84,

    [Display(Name = "Moroccan Dirham", Description = "ISO 4217 code MAD.")]
    MAD = 85,

    [Display(Name = "Moldovan Leu", Description = "ISO 4217 code MDL.")]
    MDL = 86,

    [Display(Name = "Malagasy Ariary", Description = "ISO 4217 code MGA.")]
    MGA = 87,

    [Display(Name = "Denar", Description = "ISO 4217 code MKD.")]
    MKD = 88,

    [Display(Name = "Kyat", Description = "ISO 4217 code MMK.")]
    MMK = 89,

    [Display(Name = "Tugrik", Description = "ISO 4217 code MNT.")]
    MNT = 90,

    [Display(Name = "Pataca", Description = "ISO 4217 code MOP.")]
    MOP = 91,

    [Display(Name = "Ouguiya", Description = "ISO 4217 code MRU.")]
    MRU = 92,

    [Display(Name = "Mauritius Rupee", Description = "ISO 4217 code MUR.")]
    MUR = 93,

    [Display(Name = "Rufiyaa", Description = "ISO 4217 code MVR.")]
    MVR = 94,

    [Display(Name = "Malawi Kwacha", Description = "ISO 4217 code MWK.")]
    MWK = 95,

    [Display(Name = "Mexican Peso", Description = "ISO 4217 code MXN.")]
    MXN = 96,

    [Display(Name = "Mexican Unidad de Inversion (UDI)", Description = "ISO 4217 code MXV.")]
    MXV = 97,

    [Display(Name = "Malaysian Ringgit", Description = "ISO 4217 code MYR.")]
    MYR = 98,

    [Display(Name = "Mozambique Metical", Description = "ISO 4217 code MZN.")]
    MZN = 99,

    [Display(Name = "Namibia Dollar", Description = "ISO 4217 code NAD.")]
    NAD = 100,

    [Display(Name = "Naira", Description = "ISO 4217 code NGN.")]
    NGN = 101,

    [Display(Name = "Cordoba Oro", Description = "ISO 4217 code NIO.")]
    NIO = 102,

    [Display(Name = "Norwegian Krone", Description = "ISO 4217 code NOK.")]
    NOK = 103,

    [Display(Name = "Nepalese Rupee", Description = "ISO 4217 code NPR.")]
    NPR = 104,

    [Display(Name = "New Zealand Dollar", Description = "ISO 4217 code NZD.")]
    NZD = 105,

    [Display(Name = "Rial Omani", Description = "ISO 4217 code OMR.")]
    OMR = 106,

    [Display(Name = "Balboa", Description = "ISO 4217 code PAB.")]
    PAB = 107,

    [Display(Name = "Sol", Description = "ISO 4217 code PEN.")]
    PEN = 108,

    [Display(Name = "Kina", Description = "ISO 4217 code PGK.")]
    PGK = 109,

    [Display(Name = "Philippine Peso", Description = "ISO 4217 code PHP.")]
    PHP = 110,

    [Display(Name = "Pakistan Rupee", Description = "ISO 4217 code PKR.")]
    PKR = 111,

    [Display(Name = "Zloty", Description = "ISO 4217 code PLN.")]
    PLN = 112,

    [Display(Name = "Guarani", Description = "ISO 4217 code PYG.")]
    PYG = 113,

    [Display(Name = "Qatari Rial", Description = "ISO 4217 code QAR.")]
    QAR = 114,

    [Display(Name = "Romanian Leu", Description = "ISO 4217 code RON.")]
    RON = 115,

    [Display(Name = "Serbian Dinar", Description = "ISO 4217 code RSD.")]
    RSD = 116,

    [Display(Name = "Russian Ruble", Description = "ISO 4217 code RUB.")]
    RUB = 117,

    [Display(Name = "Rwanda Franc", Description = "ISO 4217 code RWF.")]
    RWF = 118,

    [Display(Name = "Saudi Riyal", Description = "ISO 4217 code SAR.")]
    SAR = 119,

    [Display(Name = "Solomon Islands Dollar", Description = "ISO 4217 code SBD.")]
    SBD = 120,

    [Display(Name = "Seychelles Rupee", Description = "ISO 4217 code SCR.")]
    SCR = 121,

    [Display(Name = "Sudanese Pound", Description = "ISO 4217 code SDG.")]
    SDG = 122,

    [Display(Name = "Swedish Krona", Description = "ISO 4217 code SEK.")]
    SEK = 123,

    [Display(Name = "Singapore Dollar", Description = "ISO 4217 code SGD.")]
    SGD = 124,

    [Display(Name = "Saint Helena Pound", Description = "ISO 4217 code SHP.")]
    SHP = 125,

    [Display(Name = "Leone", Description = "ISO 4217 code SLE.")]
    SLE = 126,

    [Display(Name = "Somali Shilling", Description = "ISO 4217 code SOS.")]
    SOS = 127,

    [Display(Name = "Surinam Dollar", Description = "ISO 4217 code SRD.")]
    SRD = 128,

    [Display(Name = "South Sudanese Pound", Description = "ISO 4217 code SSP.")]
    SSP = 129,

    [Display(Name = "Dobra", Description = "ISO 4217 code STN.")]
    STN = 130,

    [Display(Name = "El Salvador Colon", Description = "ISO 4217 code SVC.")]
    SVC = 131,

    [Display(Name = "Syrian Pound", Description = "ISO 4217 code SYP.")]
    SYP = 132,

    [Display(Name = "Lilangeni", Description = "ISO 4217 code SZL.")]
    SZL = 133,

    [Display(Name = "Baht", Description = "ISO 4217 code THB.")]
    THB = 134,

    [Display(Name = "Somoni", Description = "ISO 4217 code TJS.")]
    TJS = 135,

    [Display(Name = "Turkmenistan New Manat", Description = "ISO 4217 code TMT.")]
    TMT = 136,

    [Display(Name = "Tunisian Dinar", Description = "ISO 4217 code TND.")]
    TND = 137,

    [Display(Name = "Pa’anga", Description = "ISO 4217 code TOP.")]
    TOP = 138,

    [Display(Name = "Turkish Lira", Description = "ISO 4217 code TRY.")]
    TRY = 139,

    [Display(Name = "Trinidad and Tobago Dollar", Description = "ISO 4217 code TTD.")]
    TTD = 140,

    [Display(Name = "New Taiwan Dollar", Description = "ISO 4217 code TWD.")]
    TWD = 141,

    [Display(Name = "Tanzanian Shilling", Description = "ISO 4217 code TZS.")]
    TZS = 142,

    [Display(Name = "Hryvnia", Description = "ISO 4217 code UAH.")]
    UAH = 143,

    [Display(Name = "Uganda Shilling", Description = "ISO 4217 code UGX.")]
    UGX = 144,

    [Display(Name = "US Dollar", Description = "ISO 4217 code USD.")]
    USD = 145,

    [Display(Name = "US Dollar (Next day)", Description = "ISO 4217 code USN.")]
    USN = 146,

    [Display(Name = "Uruguay Peso en Unidades Indexadas (UI)", Description = "ISO 4217 code UYI.")]
    UYI = 147,

    [Display(Name = "Peso Uruguayo", Description = "ISO 4217 code UYU.")]
    UYU = 148,

    [Display(Name = "Unidad Previsional", Description = "ISO 4217 code UYW.")]
    UYW = 149,

    [Display(Name = "Uzbekistan Sum", Description = "ISO 4217 code UZS.")]
    UZS = 150,

    [Display(Name = "Bolívar Soberano", Description = "ISO 4217 code VED.")]
    VED = 151,

    [Display(Name = "Bolívar Soberano", Description = "ISO 4217 code VES.")]
    VES = 152,

    [Display(Name = "Dong", Description = "ISO 4217 code VND.")]
    VND = 153,

    [Display(Name = "Vatu", Description = "ISO 4217 code VUV.")]
    VUV = 154,

    [Display(Name = "Tala", Description = "ISO 4217 code WST.")]
    WST = 155,

    [Display(Name = "Arab Accounting Dinar", Description = "ISO 4217 code XAD.")]
    XAD = 156,

    [Display(Name = "CFA Franc BEAC", Description = "ISO 4217 code XAF.")]
    XAF = 157,

    [Display(Name = "Silver", Description = "ISO 4217 code XAG.")]
    XAG = 158,

    [Display(Name = "Gold", Description = "ISO 4217 code XAU.")]
    XAU = 159,

    [Display(Name = "Bond Markets Unit European Composite Unit (EURCO)", Description = "ISO 4217 code XBA.")]
    XBA = 160,

    [Display(Name = "Bond Markets Unit European Monetary Unit (E.M.U.-6)", Description = "ISO 4217 code XBB.")]
    XBB = 161,

    [Display(Name = "Bond Markets Unit European Unit of Account 9 (E.U.A.-9)", Description = "ISO 4217 code XBC.")]
    XBC = 162,

    [Display(Name = "Bond Markets Unit European Unit of Account 17 (E.U.A.-17)", Description = "ISO 4217 code XBD.")]
    XBD = 163,

    [Display(Name = "East Caribbean Dollar", Description = "ISO 4217 code XCD.")]
    XCD = 164,

    [Display(Name = "Caribbean Guilder", Description = "ISO 4217 code XCG.")]
    XCG = 165,

    [Display(Name = "SDR (Special Drawing Right)", Description = "ISO 4217 code XDR.")]
    XDR = 166,

    [Display(Name = "CFA Franc BCEAO", Description = "ISO 4217 code XOF.")]
    XOF = 167,

    [Display(Name = "Palladium", Description = "ISO 4217 code XPD.")]
    XPD = 168,

    [Display(Name = "CFP Franc", Description = "ISO 4217 code XPF.")]
    XPF = 169,

    [Display(Name = "Platinum", Description = "ISO 4217 code XPT.")]
    XPT = 170,

    [Display(Name = "Sucre", Description = "ISO 4217 code XSU.")]
    XSU = 171,

    [Display(Name = "Codes specifically reserved for testing purposes", Description = "ISO 4217 code XTS.")]
    XTS = 172,

    [Display(Name = "ADB Unit of Account", Description = "ISO 4217 code XUA.")]
    XUA = 173,

    [Display(
        Name = "The codes assigned for transactions where no currency is involved",
        Description = "ISO 4217 code XXX.")]
    XXX = 174,

    [Display(Name = "Yemeni Rial", Description = "ISO 4217 code YER.")]
    YER = 175,

    [Display(Name = "Rand", Description = "ISO 4217 code ZAR.")]
    ZAR = 176,

    [Display(Name = "Zambian Kwacha", Description = "ISO 4217 code ZMW.")]
    ZMW = 177,

    [Display(Name = "Zimbabwe Gold", Description = "ISO 4217 code ZWG.")]
    ZWG = 178
}