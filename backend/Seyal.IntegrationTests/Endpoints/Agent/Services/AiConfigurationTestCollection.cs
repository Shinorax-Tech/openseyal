using Seyal.IntegrationTests.Setup;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Services;

[CollectionDefinition("AI configuration", DisableParallelization = true)]
public sealed class AiConfigurationTestCollection : ICollectionFixture<SeyalAppFixture>;