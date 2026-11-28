namespace Seyal.Features.Agent;

public sealed class AgentGroup : Group
{
    public AgentGroup()
    {
        Configure("agent", ep => { ep.Description(x => x.WithTags("Agentic AI")); });
    }
}