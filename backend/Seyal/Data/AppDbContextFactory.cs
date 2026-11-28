using Microsoft.EntityFrameworkCore.Design;

namespace Seyal.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var directory = Directory.GetCurrentDirectory();
        var contentRoot = File.Exists(Path.Combine(directory, "appsettings.json"))
                              ? directory
                              : File.Exists(Path.Combine(directory, "Seyal", "appsettings.json"))
                                  ? Path.Combine(directory, "Seyal")
                                  : Path.GetDirectoryName(typeof(AppDbContextFactory).Assembly.Location)!;
        var commandLine = new ConfigurationBuilder().AddCommandLine(args).Build();
        var environment = commandLine["environment"] ??
                          Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ??
                          Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environments.Development;
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                Args = args,
                ApplicationName = typeof(AppDbContextFactory).Assembly.GetName().Name,
                ContentRootPath = contentRoot,
                EnvironmentName = environment
            });
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:DefaultConnection is missing for environment '{environment}'. " +
                "Configure it in appsettings, user secrets, or ConnectionStrings__DefaultConnection.");
        }

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(
            connectionString,
            o => o.UseNetTopologySuite()).Options;

        return new(options);
    }
}