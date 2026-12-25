using DormMS.Server.Services.Interfaces;

namespace DormMS.IntegrationTests.Infrastructure;

/// <summary>Zamena za Ollamu: vraća vektor iste dimenzije kao kolona vector(1024).</summary>
public class FakeEmbeddingService : IEmbeddingService
{
    public Task<float[]> GenerateEmbeddingAsync(string text) =>
        Task.FromResult(Enumerable.Repeat(0.5f, 1024).ToArray());
}
