using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Agent;

namespace Seyal.Data.Configurations;

public class AgentSessionConfiguration : IEntityTypeConfiguration<AgentSession>
{
    public void Configure(EntityTypeBuilder<AgentSession> builder)
    {
        // Optimized for fetching an employee's chat history
        builder.HasIndex(a => new { a.OrganizationId, a.EmployeeId });

        builder.Property(a => a.Messages)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<AgentMessageRecord>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<AgentMessageRecord>>());
    }
}