namespace Seyal.Features.Files;

public sealed class FileGroup : Group
{
    public FileGroup()
    {
        Configure("files", ep => { ep.Description(x => x.WithTags("File Management")); });
    }
}