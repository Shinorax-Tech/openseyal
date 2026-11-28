using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Seyal.Domain.Enums;

/// <summary>ISO 3166-1 alpha-2 country codes. Provider support is validated separately.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CountryCode>))]
public enum CountryCode
{
    [Display(Name = "Andorra", Description = "ISO 3166-1 alpha-2 code AD.")]
    AD = 1,

    [Display(Name = "United Arab Emirates", Description = "ISO 3166-1 alpha-2 code AE.")]
    AE = 2,

    [Display(Name = "Afghanistan", Description = "ISO 3166-1 alpha-2 code AF.")]
    AF = 3,

    [Display(Name = "Antigua and Barbuda", Description = "ISO 3166-1 alpha-2 code AG.")]
    AG = 4,

    [Display(Name = "Anguilla", Description = "ISO 3166-1 alpha-2 code AI.")]
    AI = 5,

    [Display(Name = "Albania", Description = "ISO 3166-1 alpha-2 code AL.")]
    AL = 6,

    [Display(Name = "Armenia", Description = "ISO 3166-1 alpha-2 code AM.")]
    AM = 7,

    [Display(Name = "Angola", Description = "ISO 3166-1 alpha-2 code AO.")]
    AO = 8,

    [Display(Name = "Antarctica", Description = "ISO 3166-1 alpha-2 code AQ.")]
    AQ = 9,

    [Display(Name = "Argentina", Description = "ISO 3166-1 alpha-2 code AR.")]
    AR = 10,

    [Display(Name = "American Samoa", Description = "ISO 3166-1 alpha-2 code AS.")]
    AS = 11,

    [Display(Name = "Austria", Description = "ISO 3166-1 alpha-2 code AT.")]
    AT = 12,

    [Display(Name = "Australia", Description = "ISO 3166-1 alpha-2 code AU.")]
    AU = 13,

    [Display(Name = "Aruba", Description = "ISO 3166-1 alpha-2 code AW.")]
    AW = 14,

    [Display(Name = "Åland Islands", Description = "ISO 3166-1 alpha-2 code AX.")]
    AX = 15,

    [Display(Name = "Azerbaijan", Description = "ISO 3166-1 alpha-2 code AZ.")]
    AZ = 16,

    [Display(Name = "Bosnia and Herzegovina", Description = "ISO 3166-1 alpha-2 code BA.")]
    BA = 17,

    [Display(Name = "Barbados", Description = "ISO 3166-1 alpha-2 code BB.")]
    BB = 18,

    [Display(Name = "Bangladesh", Description = "ISO 3166-1 alpha-2 code BD.")]
    BD = 19,

    [Display(Name = "Belgium", Description = "ISO 3166-1 alpha-2 code BE.")]
    BE = 20,

    [Display(Name = "Burkina Faso", Description = "ISO 3166-1 alpha-2 code BF.")]
    BF = 21,

    [Display(Name = "Bulgaria", Description = "ISO 3166-1 alpha-2 code BG.")]
    BG = 22,

    [Display(Name = "Bahrain", Description = "ISO 3166-1 alpha-2 code BH.")]
    BH = 23,

    [Display(Name = "Burundi", Description = "ISO 3166-1 alpha-2 code BI.")]
    BI = 24,

    [Display(Name = "Benin", Description = "ISO 3166-1 alpha-2 code BJ.")]
    BJ = 25,

    [Display(Name = "Saint Barthélemy", Description = "ISO 3166-1 alpha-2 code BL.")]
    BL = 26,

    [Display(Name = "Bermuda", Description = "ISO 3166-1 alpha-2 code BM.")]
    BM = 27,

    [Display(Name = "Brunei Darussalam", Description = "ISO 3166-1 alpha-2 code BN.")]
    BN = 28,

    [Display(Name = "Bolivia, Plurinational State of", Description = "ISO 3166-1 alpha-2 code BO.")]
    BO = 29,

    [Display(Name = "Bonaire, Sint Eustatius and Saba", Description = "ISO 3166-1 alpha-2 code BQ.")]
    BQ = 30,

    [Display(Name = "Brazil", Description = "ISO 3166-1 alpha-2 code BR.")]
    BR = 31,

    [Display(Name = "Bahamas", Description = "ISO 3166-1 alpha-2 code BS.")]
    BS = 32,

    [Display(Name = "Bhutan", Description = "ISO 3166-1 alpha-2 code BT.")]
    BT = 33,

    [Display(Name = "Bouvet Island", Description = "ISO 3166-1 alpha-2 code BV.")]
    BV = 34,

    [Display(Name = "Botswana", Description = "ISO 3166-1 alpha-2 code BW.")]
    BW = 35,

    [Display(Name = "Belarus", Description = "ISO 3166-1 alpha-2 code BY.")]
    BY = 36,

    [Display(Name = "Belize", Description = "ISO 3166-1 alpha-2 code BZ.")]
    BZ = 37,

    [Display(Name = "Canada", Description = "ISO 3166-1 alpha-2 code CA.")]
    CA = 38,

    [Display(Name = "Cocos (Keeling) Islands", Description = "ISO 3166-1 alpha-2 code CC.")]
    CC = 39,

    [Display(Name = "Congo, The Democratic Republic of the", Description = "ISO 3166-1 alpha-2 code CD.")]
    CD = 40,

    [Display(Name = "Central African Republic", Description = "ISO 3166-1 alpha-2 code CF.")]
    CF = 41,

    [Display(Name = "Congo", Description = "ISO 3166-1 alpha-2 code CG.")]
    CG = 42,

    [Display(Name = "Switzerland", Description = "ISO 3166-1 alpha-2 code CH.")]
    CH = 43,

    [Display(Name = "Côte d'Ivoire", Description = "ISO 3166-1 alpha-2 code CI.")]
    CI = 44,

    [Display(Name = "Cook Islands", Description = "ISO 3166-1 alpha-2 code CK.")]
    CK = 45,

    [Display(Name = "Chile", Description = "ISO 3166-1 alpha-2 code CL.")]
    CL = 46,

    [Display(Name = "Cameroon", Description = "ISO 3166-1 alpha-2 code CM.")]
    CM = 47,

    [Display(Name = "China", Description = "ISO 3166-1 alpha-2 code CN.")]
    CN = 48,

    [Display(Name = "Colombia", Description = "ISO 3166-1 alpha-2 code CO.")]
    CO = 49,

    [Display(Name = "Costa Rica", Description = "ISO 3166-1 alpha-2 code CR.")]
    CR = 50,

    [Display(Name = "Cuba", Description = "ISO 3166-1 alpha-2 code CU.")]
    CU = 51,

    [Display(Name = "Cabo Verde", Description = "ISO 3166-1 alpha-2 code CV.")]
    CV = 52,

    [Display(Name = "Curaçao", Description = "ISO 3166-1 alpha-2 code CW.")]
    CW = 53,

    [Display(Name = "Christmas Island", Description = "ISO 3166-1 alpha-2 code CX.")]
    CX = 54,

    [Display(Name = "Cyprus", Description = "ISO 3166-1 alpha-2 code CY.")]
    CY = 55,

    [Display(Name = "Czechia", Description = "ISO 3166-1 alpha-2 code CZ.")]
    CZ = 56,

    [Display(Name = "Germany", Description = "ISO 3166-1 alpha-2 code DE.")]
    DE = 57,

    [Display(Name = "Djibouti", Description = "ISO 3166-1 alpha-2 code DJ.")]
    DJ = 58,

    [Display(Name = "Denmark", Description = "ISO 3166-1 alpha-2 code DK.")]
    DK = 59,

    [Display(Name = "Dominica", Description = "ISO 3166-1 alpha-2 code DM.")]
    DM = 60,

    [Display(Name = "Dominican Republic", Description = "ISO 3166-1 alpha-2 code DO.")]
    DO = 61,

    [Display(Name = "Algeria", Description = "ISO 3166-1 alpha-2 code DZ.")]
    DZ = 62,

    [Display(Name = "Ecuador", Description = "ISO 3166-1 alpha-2 code EC.")]
    EC = 63,

    [Display(Name = "Estonia", Description = "ISO 3166-1 alpha-2 code EE.")]
    EE = 64,

    [Display(Name = "Egypt", Description = "ISO 3166-1 alpha-2 code EG.")]
    EG = 65,

    [Display(Name = "Western Sahara", Description = "ISO 3166-1 alpha-2 code EH.")]
    EH = 66,

    [Display(Name = "Eritrea", Description = "ISO 3166-1 alpha-2 code ER.")]
    ER = 67,

    [Display(Name = "Spain", Description = "ISO 3166-1 alpha-2 code ES.")]
    ES = 68,

    [Display(Name = "Ethiopia", Description = "ISO 3166-1 alpha-2 code ET.")]
    ET = 69,

    [Display(Name = "Finland", Description = "ISO 3166-1 alpha-2 code FI.")]
    FI = 70,

    [Display(Name = "Fiji", Description = "ISO 3166-1 alpha-2 code FJ.")]
    FJ = 71,

    [Display(Name = "Falkland Islands (Malvinas)", Description = "ISO 3166-1 alpha-2 code FK.")]
    FK = 72,

    [Display(Name = "Micronesia, Federated States of", Description = "ISO 3166-1 alpha-2 code FM.")]
    FM = 73,

    [Display(Name = "Faroe Islands", Description = "ISO 3166-1 alpha-2 code FO.")]
    FO = 74,

    [Display(Name = "France", Description = "ISO 3166-1 alpha-2 code FR.")]
    FR = 75,

    [Display(Name = "Gabon", Description = "ISO 3166-1 alpha-2 code GA.")]
    GA = 76,

    [Display(Name = "United Kingdom", Description = "ISO 3166-1 alpha-2 code GB.")]
    GB = 77,

    [Display(Name = "Grenada", Description = "ISO 3166-1 alpha-2 code GD.")]
    GD = 78,

    [Display(Name = "Georgia", Description = "ISO 3166-1 alpha-2 code GE.")]
    GE = 79,

    [Display(Name = "French Guiana", Description = "ISO 3166-1 alpha-2 code GF.")]
    GF = 80,

    [Display(Name = "Guernsey", Description = "ISO 3166-1 alpha-2 code GG.")]
    GG = 81,

    [Display(Name = "Ghana", Description = "ISO 3166-1 alpha-2 code GH.")]
    GH = 82,

    [Display(Name = "Gibraltar", Description = "ISO 3166-1 alpha-2 code GI.")]
    GI = 83,

    [Display(Name = "Greenland", Description = "ISO 3166-1 alpha-2 code GL.")]
    GL = 84,

    [Display(Name = "Gambia", Description = "ISO 3166-1 alpha-2 code GM.")]
    GM = 85,

    [Display(Name = "Guinea", Description = "ISO 3166-1 alpha-2 code GN.")]
    GN = 86,

    [Display(Name = "Guadeloupe", Description = "ISO 3166-1 alpha-2 code GP.")]
    GP = 87,

    [Display(Name = "Equatorial Guinea", Description = "ISO 3166-1 alpha-2 code GQ.")]
    GQ = 88,

    [Display(Name = "Greece", Description = "ISO 3166-1 alpha-2 code GR.")]
    GR = 89,

    [Display(Name = "South Georgia and the South Sandwich Islands", Description = "ISO 3166-1 alpha-2 code GS.")]
    GS = 90,

    [Display(Name = "Guatemala", Description = "ISO 3166-1 alpha-2 code GT.")]
    GT = 91,

    [Display(Name = "Guam", Description = "ISO 3166-1 alpha-2 code GU.")]
    GU = 92,

    [Display(Name = "Guinea-Bissau", Description = "ISO 3166-1 alpha-2 code GW.")]
    GW = 93,

    [Display(Name = "Guyana", Description = "ISO 3166-1 alpha-2 code GY.")]
    GY = 94,

    [Display(Name = "Hong Kong", Description = "ISO 3166-1 alpha-2 code HK.")]
    HK = 95,

    [Display(Name = "Heard Island and McDonald Islands", Description = "ISO 3166-1 alpha-2 code HM.")]
    HM = 96,

    [Display(Name = "Honduras", Description = "ISO 3166-1 alpha-2 code HN.")]
    HN = 97,

    [Display(Name = "Croatia", Description = "ISO 3166-1 alpha-2 code HR.")]
    HR = 98,

    [Display(Name = "Haiti", Description = "ISO 3166-1 alpha-2 code HT.")]
    HT = 99,

    [Display(Name = "Hungary", Description = "ISO 3166-1 alpha-2 code HU.")]
    HU = 100,

    [Display(Name = "Indonesia", Description = "ISO 3166-1 alpha-2 code ID.")]
    ID = 101,

    [Display(Name = "Ireland", Description = "ISO 3166-1 alpha-2 code IE.")]
    IE = 102,

    [Display(Name = "Israel", Description = "ISO 3166-1 alpha-2 code IL.")]
    IL = 103,

    [Display(Name = "Isle of Man", Description = "ISO 3166-1 alpha-2 code IM.")]
    IM = 104,

    [Display(Name = "India", Description = "ISO 3166-1 alpha-2 code IN.")]
    IN = 105,

    [Display(Name = "British Indian Ocean Territory", Description = "ISO 3166-1 alpha-2 code IO.")]
    IO = 106,

    [Display(Name = "Iraq", Description = "ISO 3166-1 alpha-2 code IQ.")]
    IQ = 107,

    [Display(Name = "Iran, Islamic Republic of", Description = "ISO 3166-1 alpha-2 code IR.")]
    IR = 108,

    [Display(Name = "Iceland", Description = "ISO 3166-1 alpha-2 code IS.")]
    IS = 109,

    [Display(Name = "Italy", Description = "ISO 3166-1 alpha-2 code IT.")]
    IT = 110,

    [Display(Name = "Jersey", Description = "ISO 3166-1 alpha-2 code JE.")]
    JE = 111,

    [Display(Name = "Jamaica", Description = "ISO 3166-1 alpha-2 code JM.")]
    JM = 112,

    [Display(Name = "Jordan", Description = "ISO 3166-1 alpha-2 code JO.")]
    JO = 113,

    [Display(Name = "Japan", Description = "ISO 3166-1 alpha-2 code JP.")]
    JP = 114,

    [Display(Name = "Kenya", Description = "ISO 3166-1 alpha-2 code KE.")]
    KE = 115,

    [Display(Name = "Kyrgyzstan", Description = "ISO 3166-1 alpha-2 code KG.")]
    KG = 116,

    [Display(Name = "Cambodia", Description = "ISO 3166-1 alpha-2 code KH.")]
    KH = 117,

    [Display(Name = "Kiribati", Description = "ISO 3166-1 alpha-2 code KI.")]
    KI = 118,

    [Display(Name = "Comoros", Description = "ISO 3166-1 alpha-2 code KM.")]
    KM = 119,

    [Display(Name = "Saint Kitts and Nevis", Description = "ISO 3166-1 alpha-2 code KN.")]
    KN = 120,

    [Display(Name = "Korea, Democratic People's Republic of", Description = "ISO 3166-1 alpha-2 code KP.")]
    KP = 121,

    [Display(Name = "Korea, Republic of", Description = "ISO 3166-1 alpha-2 code KR.")]
    KR = 122,

    [Display(Name = "Kuwait", Description = "ISO 3166-1 alpha-2 code KW.")]
    KW = 123,

    [Display(Name = "Cayman Islands", Description = "ISO 3166-1 alpha-2 code KY.")]
    KY = 124,

    [Display(Name = "Kazakhstan", Description = "ISO 3166-1 alpha-2 code KZ.")]
    KZ = 125,

    [Display(Name = "Lao People's Democratic Republic", Description = "ISO 3166-1 alpha-2 code LA.")]
    LA = 126,

    [Display(Name = "Lebanon", Description = "ISO 3166-1 alpha-2 code LB.")]
    LB = 127,

    [Display(Name = "Saint Lucia", Description = "ISO 3166-1 alpha-2 code LC.")]
    LC = 128,

    [Display(Name = "Liechtenstein", Description = "ISO 3166-1 alpha-2 code LI.")]
    LI = 129,

    [Display(Name = "Sri Lanka", Description = "ISO 3166-1 alpha-2 code LK.")]
    LK = 130,

    [Display(Name = "Liberia", Description = "ISO 3166-1 alpha-2 code LR.")]
    LR = 131,

    [Display(Name = "Lesotho", Description = "ISO 3166-1 alpha-2 code LS.")]
    LS = 132,

    [Display(Name = "Lithuania", Description = "ISO 3166-1 alpha-2 code LT.")]
    LT = 133,

    [Display(Name = "Luxembourg", Description = "ISO 3166-1 alpha-2 code LU.")]
    LU = 134,

    [Display(Name = "Latvia", Description = "ISO 3166-1 alpha-2 code LV.")]
    LV = 135,

    [Display(Name = "Libya", Description = "ISO 3166-1 alpha-2 code LY.")]
    LY = 136,

    [Display(Name = "Morocco", Description = "ISO 3166-1 alpha-2 code MA.")]
    MA = 137,

    [Display(Name = "Monaco", Description = "ISO 3166-1 alpha-2 code MC.")]
    MC = 138,

    [Display(Name = "Moldova, Republic of", Description = "ISO 3166-1 alpha-2 code MD.")]
    MD = 139,

    [Display(Name = "Montenegro", Description = "ISO 3166-1 alpha-2 code ME.")]
    ME = 140,

    [Display(Name = "Saint Martin (French part)", Description = "ISO 3166-1 alpha-2 code MF.")]
    MF = 141,

    [Display(Name = "Madagascar", Description = "ISO 3166-1 alpha-2 code MG.")]
    MG = 142,

    [Display(Name = "Marshall Islands", Description = "ISO 3166-1 alpha-2 code MH.")]
    MH = 143,

    [Display(Name = "North Macedonia", Description = "ISO 3166-1 alpha-2 code MK.")]
    MK = 144,

    [Display(Name = "Mali", Description = "ISO 3166-1 alpha-2 code ML.")]
    ML = 145,

    [Display(Name = "Myanmar", Description = "ISO 3166-1 alpha-2 code MM.")]
    MM = 146,

    [Display(Name = "Mongolia", Description = "ISO 3166-1 alpha-2 code MN.")]
    MN = 147,

    [Display(Name = "Macao", Description = "ISO 3166-1 alpha-2 code MO.")]
    MO = 148,

    [Display(Name = "Northern Mariana Islands", Description = "ISO 3166-1 alpha-2 code MP.")]
    MP = 149,

    [Display(Name = "Martinique", Description = "ISO 3166-1 alpha-2 code MQ.")]
    MQ = 150,

    [Display(Name = "Mauritania", Description = "ISO 3166-1 alpha-2 code MR.")]
    MR = 151,

    [Display(Name = "Montserrat", Description = "ISO 3166-1 alpha-2 code MS.")]
    MS = 152,

    [Display(Name = "Malta", Description = "ISO 3166-1 alpha-2 code MT.")]
    MT = 153,

    [Display(Name = "Mauritius", Description = "ISO 3166-1 alpha-2 code MU.")]
    MU = 154,

    [Display(Name = "Maldives", Description = "ISO 3166-1 alpha-2 code MV.")]
    MV = 155,

    [Display(Name = "Malawi", Description = "ISO 3166-1 alpha-2 code MW.")]
    MW = 156,

    [Display(Name = "Mexico", Description = "ISO 3166-1 alpha-2 code MX.")]
    MX = 157,

    [Display(Name = "Malaysia", Description = "ISO 3166-1 alpha-2 code MY.")]
    MY = 158,

    [Display(Name = "Mozambique", Description = "ISO 3166-1 alpha-2 code MZ.")]
    MZ = 159,

    [Display(Name = "Namibia", Description = "ISO 3166-1 alpha-2 code NA.")]
    NA = 160,

    [Display(Name = "New Caledonia", Description = "ISO 3166-1 alpha-2 code NC.")]
    NC = 161,

    [Display(Name = "Niger", Description = "ISO 3166-1 alpha-2 code NE.")]
    NE = 162,

    [Display(Name = "Norfolk Island", Description = "ISO 3166-1 alpha-2 code NF.")]
    NF = 163,

    [Display(Name = "Nigeria", Description = "ISO 3166-1 alpha-2 code NG.")]
    NG = 164,

    [Display(Name = "Nicaragua", Description = "ISO 3166-1 alpha-2 code NI.")]
    NI = 165,

    [Display(Name = "Netherlands", Description = "ISO 3166-1 alpha-2 code NL.")]
    NL = 166,

    [Display(Name = "Norway", Description = "ISO 3166-1 alpha-2 code NO.")]
    NO = 167,

    [Display(Name = "Nepal", Description = "ISO 3166-1 alpha-2 code NP.")]
    NP = 168,

    [Display(Name = "Nauru", Description = "ISO 3166-1 alpha-2 code NR.")]
    NR = 169,

    [Display(Name = "Niue", Description = "ISO 3166-1 alpha-2 code NU.")]
    NU = 170,

    [Display(Name = "New Zealand", Description = "ISO 3166-1 alpha-2 code NZ.")]
    NZ = 171,

    [Display(Name = "Oman", Description = "ISO 3166-1 alpha-2 code OM.")]
    OM = 172,

    [Display(Name = "Panama", Description = "ISO 3166-1 alpha-2 code PA.")]
    PA = 173,

    [Display(Name = "Peru", Description = "ISO 3166-1 alpha-2 code PE.")]
    PE = 174,

    [Display(Name = "French Polynesia", Description = "ISO 3166-1 alpha-2 code PF.")]
    PF = 175,

    [Display(Name = "Papua New Guinea", Description = "ISO 3166-1 alpha-2 code PG.")]
    PG = 176,

    [Display(Name = "Philippines", Description = "ISO 3166-1 alpha-2 code PH.")]
    PH = 177,

    [Display(Name = "Pakistan", Description = "ISO 3166-1 alpha-2 code PK.")]
    PK = 178,

    [Display(Name = "Poland", Description = "ISO 3166-1 alpha-2 code PL.")]
    PL = 179,

    [Display(Name = "Saint Pierre and Miquelon", Description = "ISO 3166-1 alpha-2 code PM.")]
    PM = 180,

    [Display(Name = "Pitcairn", Description = "ISO 3166-1 alpha-2 code PN.")]
    PN = 181,

    [Display(Name = "Puerto Rico", Description = "ISO 3166-1 alpha-2 code PR.")]
    PR = 182,

    [Display(Name = "Palestine, State of", Description = "ISO 3166-1 alpha-2 code PS.")]
    PS = 183,

    [Display(Name = "Portugal", Description = "ISO 3166-1 alpha-2 code PT.")]
    PT = 184,

    [Display(Name = "Palau", Description = "ISO 3166-1 alpha-2 code PW.")]
    PW = 185,

    [Display(Name = "Paraguay", Description = "ISO 3166-1 alpha-2 code PY.")]
    PY = 186,

    [Display(Name = "Qatar", Description = "ISO 3166-1 alpha-2 code QA.")]
    QA = 187,

    [Display(Name = "Réunion", Description = "ISO 3166-1 alpha-2 code RE.")]
    RE = 188,

    [Display(Name = "Romania", Description = "ISO 3166-1 alpha-2 code RO.")]
    RO = 189,

    [Display(Name = "Serbia", Description = "ISO 3166-1 alpha-2 code RS.")]
    RS = 190,

    [Display(Name = "Russian Federation", Description = "ISO 3166-1 alpha-2 code RU.")]
    RU = 191,

    [Display(Name = "Rwanda", Description = "ISO 3166-1 alpha-2 code RW.")]
    RW = 192,

    [Display(Name = "Saudi Arabia", Description = "ISO 3166-1 alpha-2 code SA.")]
    SA = 193,

    [Display(Name = "Solomon Islands", Description = "ISO 3166-1 alpha-2 code SB.")]
    SB = 194,

    [Display(Name = "Seychelles", Description = "ISO 3166-1 alpha-2 code SC.")]
    SC = 195,

    [Display(Name = "Sudan", Description = "ISO 3166-1 alpha-2 code SD.")]
    SD = 196,

    [Display(Name = "Sweden", Description = "ISO 3166-1 alpha-2 code SE.")]
    SE = 197,

    [Display(Name = "Singapore", Description = "ISO 3166-1 alpha-2 code SG.")]
    SG = 198,

    [Display(Name = "Saint Helena, Ascension and Tristan da Cunha", Description = "ISO 3166-1 alpha-2 code SH.")]
    SH = 199,

    [Display(Name = "Slovenia", Description = "ISO 3166-1 alpha-2 code SI.")]
    SI = 200,

    [Display(Name = "Svalbard and Jan Mayen", Description = "ISO 3166-1 alpha-2 code SJ.")]
    SJ = 201,

    [Display(Name = "Slovakia", Description = "ISO 3166-1 alpha-2 code SK.")]
    SK = 202,

    [Display(Name = "Sierra Leone", Description = "ISO 3166-1 alpha-2 code SL.")]
    SL = 203,

    [Display(Name = "San Marino", Description = "ISO 3166-1 alpha-2 code SM.")]
    SM = 204,

    [Display(Name = "Senegal", Description = "ISO 3166-1 alpha-2 code SN.")]
    SN = 205,

    [Display(Name = "Somalia", Description = "ISO 3166-1 alpha-2 code SO.")]
    SO = 206,

    [Display(Name = "Suriname", Description = "ISO 3166-1 alpha-2 code SR.")]
    SR = 207,

    [Display(Name = "South Sudan", Description = "ISO 3166-1 alpha-2 code SS.")]
    SS = 208,

    [Display(Name = "Sao Tome and Principe", Description = "ISO 3166-1 alpha-2 code ST.")]
    ST = 209,

    [Display(Name = "El Salvador", Description = "ISO 3166-1 alpha-2 code SV.")]
    SV = 210,

    [Display(Name = "Sint Maarten (Dutch part)", Description = "ISO 3166-1 alpha-2 code SX.")]
    SX = 211,

    [Display(Name = "Syrian Arab Republic", Description = "ISO 3166-1 alpha-2 code SY.")]
    SY = 212,

    [Display(Name = "Eswatini", Description = "ISO 3166-1 alpha-2 code SZ.")]
    SZ = 213,

    [Display(Name = "Turks and Caicos Islands", Description = "ISO 3166-1 alpha-2 code TC.")]
    TC = 214,

    [Display(Name = "Chad", Description = "ISO 3166-1 alpha-2 code TD.")]
    TD = 215,

    [Display(Name = "French Southern Territories", Description = "ISO 3166-1 alpha-2 code TF.")]
    TF = 216,

    [Display(Name = "Togo", Description = "ISO 3166-1 alpha-2 code TG.")]
    TG = 217,

    [Display(Name = "Thailand", Description = "ISO 3166-1 alpha-2 code TH.")]
    TH = 218,

    [Display(Name = "Tajikistan", Description = "ISO 3166-1 alpha-2 code TJ.")]
    TJ = 219,

    [Display(Name = "Tokelau", Description = "ISO 3166-1 alpha-2 code TK.")]
    TK = 220,

    [Display(Name = "Timor-Leste", Description = "ISO 3166-1 alpha-2 code TL.")]
    TL = 221,

    [Display(Name = "Turkmenistan", Description = "ISO 3166-1 alpha-2 code TM.")]
    TM = 222,

    [Display(Name = "Tunisia", Description = "ISO 3166-1 alpha-2 code TN.")]
    TN = 223,

    [Display(Name = "Tonga", Description = "ISO 3166-1 alpha-2 code TO.")]
    TO = 224,

    [Display(Name = "Türkiye", Description = "ISO 3166-1 alpha-2 code TR.")]
    TR = 225,

    [Display(Name = "Trinidad and Tobago", Description = "ISO 3166-1 alpha-2 code TT.")]
    TT = 226,

    [Display(Name = "Tuvalu", Description = "ISO 3166-1 alpha-2 code TV.")]
    TV = 227,

    [Display(Name = "Taiwan, Province of China", Description = "ISO 3166-1 alpha-2 code TW.")]
    TW = 228,

    [Display(Name = "Tanzania, United Republic of", Description = "ISO 3166-1 alpha-2 code TZ.")]
    TZ = 229,

    [Display(Name = "Ukraine", Description = "ISO 3166-1 alpha-2 code UA.")]
    UA = 230,

    [Display(Name = "Uganda", Description = "ISO 3166-1 alpha-2 code UG.")]
    UG = 231,

    [Display(Name = "United States Minor Outlying Islands", Description = "ISO 3166-1 alpha-2 code UM.")]
    UM = 232,

    [Display(Name = "United States", Description = "ISO 3166-1 alpha-2 code US.")]
    US = 233,

    [Display(Name = "Uruguay", Description = "ISO 3166-1 alpha-2 code UY.")]
    UY = 234,

    [Display(Name = "Uzbekistan", Description = "ISO 3166-1 alpha-2 code UZ.")]
    UZ = 235,

    [Display(Name = "Holy See (Vatican City State)", Description = "ISO 3166-1 alpha-2 code VA.")]
    VA = 236,

    [Display(Name = "Saint Vincent and the Grenadines", Description = "ISO 3166-1 alpha-2 code VC.")]
    VC = 237,

    [Display(Name = "Venezuela, Bolivarian Republic of", Description = "ISO 3166-1 alpha-2 code VE.")]
    VE = 238,

    [Display(Name = "Virgin Islands, British", Description = "ISO 3166-1 alpha-2 code VG.")]
    VG = 239,

    [Display(Name = "Virgin Islands, U.S.", Description = "ISO 3166-1 alpha-2 code VI.")]
    VI = 240,

    [Display(Name = "Viet Nam", Description = "ISO 3166-1 alpha-2 code VN.")]
    VN = 241,

    [Display(Name = "Vanuatu", Description = "ISO 3166-1 alpha-2 code VU.")]
    VU = 242,

    [Display(Name = "Wallis and Futuna", Description = "ISO 3166-1 alpha-2 code WF.")]
    WF = 243,

    [Display(Name = "Samoa", Description = "ISO 3166-1 alpha-2 code WS.")]
    WS = 244,

    [Display(Name = "Yemen", Description = "ISO 3166-1 alpha-2 code YE.")]
    YE = 245,

    [Display(Name = "Mayotte", Description = "ISO 3166-1 alpha-2 code YT.")]
    YT = 246,

    [Display(Name = "South Africa", Description = "ISO 3166-1 alpha-2 code ZA.")]
    ZA = 247,

    [Display(Name = "Zambia", Description = "ISO 3166-1 alpha-2 code ZM.")]
    ZM = 248,

    [Display(Name = "Zimbabwe", Description = "ISO 3166-1 alpha-2 code ZW.")]
    ZW = 249
}