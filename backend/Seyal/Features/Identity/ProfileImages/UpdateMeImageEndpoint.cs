using System.Globalization;
using FluentValidation;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.ProfileImages;

public class UploadMeImageRequest
{
    public IFormFile File { get; set; } = null!;
}

public class UploadMeImageValidator : Validator<UploadMeImageRequest>
{
    private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] AllowedContentTypes = ["image/jpeg", "image/png", "image/webp", "image/svg+xml"];

    public UploadMeImageValidator()
    {
        RuleFor(x => x.File)
            .NotNull().WithMessage("An image file is required.")
            .Must(f => f is { Length: <= MaxFileSize }).WithMessage("File size cannot exceed 5 MB.")
            .Must(f => f != null && AllowedContentTypes.Contains(f.ContentType.ToLower(CultureInfo.InvariantCulture)))
            .WithMessage("Only JPEG, PNG, WebP, and SVG images are allowed.");
    }
}

public class UpdateMeImageEndpoint(ICurrentUserService currentUser, IProfileImageService imageService)
    : Endpoint<UploadMeImageRequest, ProfileImageResponse>
{
    public override void Configure()
    {
        Put("me/profile-image");
        Group<IdentityGroup>();
        AllowFileUploads();
    }

    public override async Task HandleAsync(UploadMeImageRequest req, CancellationToken ct)
    {
        if (currentUser.UserId == null)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        var response = await imageService.UpsertImageAsync(currentUser.UserId.Value, ImageType.User, req.File, ct);
        await Send.OkAsync(response, ct);
    }
}