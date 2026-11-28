namespace Seyal.Features.Common;

public class BatchOperationResponse
{
    public int TotalProcessed { get; set; }
    public List<BatchSuccess> Successful { get; set; } = [];
    public List<BatchFailure> Failed { get; set; } = [];
}

public class BatchSuccess
{
    public int Index { get; set; }
    public Guid Id { get; set; }
    public int Status { get; set; }
    public string? ConcurrencyToken { get; set; }
}

public class BatchFailure
{
    public int Index { get; set; }
    public int Status { get; set; }
    public Dictionary<string, string[]> Errors { get; set; } = [];
}