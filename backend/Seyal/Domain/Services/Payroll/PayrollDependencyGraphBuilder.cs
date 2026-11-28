using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public record ComponentNode(Guid Id, string SystemName, PayslipLineItemType Type, string[] DependsOn);

public interface IPayrollDependencyGraphBuilder
{
    /// <summary>
    /// Performs a Topological Sort (Kahn's Algorithm) on payroll components.
    /// Throws an exception if a circular dependency is detected.
    /// </summary>
    List<Guid> BuildExecutionOrder(IEnumerable<ComponentNode> components);
}

public class PayrollDependencyGraphBuilder : IPayrollDependencyGraphBuilder
{
    public List<Guid> BuildExecutionOrder(IEnumerable<ComponentNode> components)
    {
        var nodes = components.ToList();
        var executionOrder = new List<Guid>();

        // Map SystemName to Guid for quick lookups
        var nameToIdMap = nodes.ToDictionary(n => n.SystemName, n => n.Id);

        // Adjacency list: Node -> Nodes that depend on it
        var adjList = new Dictionary<string, List<string>>();

        // In-degree: Node -> Number of dependencies it has
        var inDegree = new Dictionary<string, int>();

        // Initialize graph
        foreach (var node in nodes)
        {
            if (!adjList.ContainsKey(node.SystemName))
                adjList[node.SystemName] = [];

            inDegree[node.SystemName] = 0;
        }

        // Build edges
        foreach (var node in nodes)
        {
            if (node.Type == PayslipLineItemType.Earning && node.DependsOn.Contains("total_gross"))
            {
                throw new InvalidOperationException(
                    $"Earning component '{node.SystemName}' cannot depend on 'total_gross' as it creates a circular reference.");
            }

            foreach (var dependency in node.DependsOn)
            {
                // Only build edges for variables that are actual components in our graph.
                // Ignore system variables like 'total_gross' or 'actual_days_in_a_month'.
                if (!nameToIdMap.ContainsKey(dependency))
                    continue;

                if (!adjList.ContainsKey(dependency))
                    adjList[dependency] = [];

                adjList[dependency].Add(node.SystemName);
                inDegree[node.SystemName]++;
            }
        }

        // Queue for nodes with no dependencies (in-degree == 0)
        var queue = new Queue<string>();
        foreach (var kvp in inDegree.Where(kvp => kvp.Value == 0))
            queue.Enqueue(kvp.Key);

        // Kahn's Algorithm
        var processedCount = 0;

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            executionOrder.Add(nameToIdMap[current]);
            processedCount++;

            foreach (var neighbor in adjList[current])
            {
                inDegree[neighbor]--;
                if (inDegree[neighbor] == 0)
                    queue.Enqueue(neighbor);
            }
        }

        // Cycle Detection
        if (processedCount != nodes.Count)
        {
            // Find which components are stuck in the cycle
            var cyclicalNodes = inDegree.Where(kvp => kvp.Value > 0).Select(kvp => kvp.Key).ToList();

            throw new InvalidOperationException(
                $"Circular dependency detected in payroll components. Affected components: {string.Join(", ", cyclicalNodes)}");
        }

        return executionOrder;
    }
}