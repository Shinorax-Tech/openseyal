namespace Seyal.Features.Common.Schema;

[Flags]
public enum ApiOps
{
    None = 0,
    Read = 1,
    Create = 2,
    Update = 4,
    Delete = 8,
    BatchCreate = 16,
    BatchUpdate = 32,
    BatchDelete = 64,
    Crud = Read | Create | Update | Delete,
    BatchAll = BatchCreate | BatchUpdate | BatchDelete,
    All = Crud | BatchAll
}

[AttributeUsage(AttributeTargets.Class)]
public class ApiResourceAttribute(string resourceName) : Attribute
{
    public string ResourceName { get; } = resourceName;
    public ApiOps Operations { get; set; } = ApiOps.Crud;
}