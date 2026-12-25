using DormMS.Server.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace DormMS.IntegrationTests.Infrastructure;

/// <summary>
/// Pokreće ceo API u memoriji, sa pravim PostgreSQL-om u Docker kontejneru.
/// Migracije primenjuje sam Program.cs, kao i u produkciji.
/// </summary>
public class DormMsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-Test-123!";

    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("ankane/pgvector:latest").Build();

    private readonly string _uploadsPath =
        Path.Combine(Path.GetTempPath(), $"dormms-tests-{Guid.NewGuid():N}");

    private Respawner _respawner = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting, a ne ConfigureAppConfiguration: Program.cs čita JWT ključ
        // i connection string pre poziva Build().
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("JwtSettings:Key", "samo-za-testove-kljuc-duzi-od-32-bajta!");
        builder.UseSetting("AdminSeed:Email", AdminEmail);
        builder.UseSetting("AdminSeed:Password", AdminPassword);
        builder.UseSetting("Seed:DemoData", "false");
        builder.UseSetting("FileStorage:UploadsPath", _uploadsPath);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmbeddingService>();
            services.AddSingleton<IEmbeddingService, FakeEmbeddingService>();
        });
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Pristup Services pokreće aplikaciju, a time i migracije i seed.
        _ = Services;

        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory", "KnowledgeBaseEntries"]
        });
    }

    /// <summary>Prazni bazu i ponovo upisuje admina, da svaki test krene od istog stanja.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);

        await Services.SeedDefaultUsersAsync(Services.GetRequiredService<IConfiguration>());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();

        if (Directory.Exists(_uploadsPath))
            Directory.Delete(_uploadsPath, recursive: true);
    }
}
