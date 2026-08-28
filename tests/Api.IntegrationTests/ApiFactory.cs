using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Api.IntegrationTests;

/// <summary>
/// Boots the real API in-process against a throwaway Postgres container.
///
/// The API is compiled from source here (ProjectReference), against whatever framework
/// DLLs sit in $(FrameworkLibPath). That is the seam the pipeline drives: the API's own
/// workflow extracts them from base-build:latest, the framework's workflow extracts them
/// from the candidate image it just built. Same test code, different bits under it.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Image pinned in the constructor rather than .WithImage() — the parameterless
    // builder is obsolete as of Testcontainers 4.10.
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async ValueTask InitializeAsync()
    {
        await _db.StartAsync();

        // Force the host to build now. Program.cs creates the schema at startup, so a
        // connection or migration failure belongs here — not inside the first test with
        // a container already leaked.
        _ = Services;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting, not ConfigureAppConfiguration: the latter appends a source that
        // loses to anything already loaded from appsettings. This writes host
        // configuration, which wins.
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    /// One container for the assembly. The notes table is append-only here, so the
    /// tests assert on what they inserted rather than on a total count.
    public const string Name = "api";
}
