using System.Globalization;
using FluentValidation;

namespace Seyal.Features.CoreHR.ProfileImages;

public class ProfileImageResponse
{
    public DateTime? DeletedAt { get; set; }
    public string Url { get; set; } = string.Empty;

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UploadImageRequest
{
    public Guid Id { get; set; }

    public IFormFile File { get; set; } = null!;
}

public class UploadImageValidator : Validator<UploadImageRequest>
{
    private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] _allowedContentTypes = ["image/jpeg", "image/png", "image/webp", "image/svg+xml"];

    public UploadImageValidator()
    {
        RuleFor(x => x.File)
            .NotNull().WithMessage("An image file is required.")
            .Must(f => f is { Length: <= MaxFileSize })
            .WithMessage("File size cannot exceed 5 MB.")
            .Must(f => f != null && _allowedContentTypes.Contains(f.ContentType.ToLower(CultureInfo.InvariantCulture)))
            .WithMessage("Only JPEG, PNG, WebP, and SVG images are allowed.");
    }
}

public class DeleteImageRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}