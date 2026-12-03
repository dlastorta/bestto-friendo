using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace TournamentManager.Tests;

public sealed class DocumentationEndpointsTests
{
    [Theory]
    [InlineData("Development", "/swagger/index.html", HttpStatusCode.OK)]
    [InlineData("Development", "/swagger/swagger-ui-bundle.js", HttpStatusCode.OK)]
    [InlineData("Development", "/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("Production", "/swagger/index.html", HttpStatusCode.NotFound)]
    [InlineData("Production", "/swagger/swagger-ui-bundle.js", HttpStatusCode.NotFound)]
    [InlineData("Production", "/openapi/v1.json", HttpStatusCode.NotFound)]
    [InlineData("Staging", "/swagger/index.html", HttpStatusCode.NotFound)]
    [InlineData("Staging", "/openapi/v1.json", HttpStatusCode.NotFound)]
    public async Task DocumentationIsAvailableOnlyInDevelopment(string environment, string path, HttpStatusCode expected)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            // Documentation must not connect to PostgreSQL, even when it is unavailable.
            builder.UseSetting("ConnectionStrings:TournamentDb", "Host=127.0.0.1;Port=1;Database=unavailable;Username=unused;Timeout=1");
        });
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        if (environment == "Development" && path.EndsWith(".json"))
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var paths = document.RootElement.GetProperty("paths");
            Assert.True(paths.TryGetProperty("/api/auth/login", out _));
            Assert.True(paths.TryGetProperty("/api/public/metagame", out _));
            Assert.True(paths.TryGetProperty("/api/health/live", out _));
        }
    }
}
