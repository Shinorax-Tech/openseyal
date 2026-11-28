using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class SystemAiConfigurationConfiguration : IEntityTypeConfiguration<SystemAiConfiguration>
{
    public void Configure(EntityTypeBuilder<SystemAiConfiguration> builder)
    {
        builder.Property(x => x.SystemPrompt).HasMaxLength(16384);
        builder.Property(x => x.ModelName).HasMaxLength(100);
    }
}