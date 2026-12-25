using System.Net.Http.Headers;
using System.Net.Http.Json;
using DormMS.Server.DTOs;
using DormMS.Server.Models;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace DormMS.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<DormMsApiFactory>
{
    public const string Name = "Api";
}

/// <summary>Zajednička osnova: jedan kontejner za sve testove, prazna baza pre svakog testa.</summary>
[Collection(ApiCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly DormMsApiFactory _factory;

    protected TestDataBuilder Data { get; }

    protected IntegrationTestBase(DormMsApiFactory factory)
    {
        _factory = factory;
        Data = new TestDataBuilder(factory.Services);
    }

    public Task InitializeAsync() => _factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient CreateAnonymousClient() => _factory.CreateClient();

    /// <summary>Prijavljuje korisnika kroz pravi login endpoint i vraća klijent sa njegovim tokenom.</summary>
    protected async Task<HttpClient> LoginAsync(string email, string password = TestDataBuilder.Password)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequestDto { Email = email, Password = password });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        auth!.Token.Should().NotBeNullOrEmpty();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    protected Task<HttpClient> LoginAsAdminAsync() =>
        LoginAsync(DormMsApiFactory.AdminEmail, DormMsApiFactory.AdminPassword);

    /// <summary>Čita stanje iz baze kroz nov DbContext, nezavisno od konteksta koji je koristio API.</summary>
    protected async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
