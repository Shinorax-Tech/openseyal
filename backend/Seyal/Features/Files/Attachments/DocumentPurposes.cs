using Seyal.Domain.Enums;

namespace Seyal.Features.Files.Attachments;

internal static class DocumentPurposes
{
    public static IReadOnlyList<FilePurpose> EmployeeDocuments { get; } = Array.AsReadOnly(
    [
        FilePurpose.Contract,
        FilePurpose.IdProof,
        FilePurpose.Document,
        FilePurpose.AddressProof,
        FilePurpose.EducationalCertificate,
        FilePurpose.ExperienceLetter,
        FilePurpose.OfferLetter,
        FilePurpose.Other
    ]);
}