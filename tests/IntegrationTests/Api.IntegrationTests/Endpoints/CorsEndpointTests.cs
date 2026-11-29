using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Api.IntegrationTests.Endpoints;

/// <summary>
/// Integration tests for the CORS policy: only the configured origins (<c>Cors:AllowedOrigins</c>)
/// are allowed, and the CORS headers are present even on 401 responses.
/// </summary>
[TestFixture]
public sealed class CorsEndpointTests : IntegrationTestBase
{
    private const string ConfiguredOrigin = CustomWebApplicationFactory.AllowedOrigin;
    private const string LocalOrigin = "http://localhost:4200";
    private const string AllowOriginHeader = "Access-Control-Allow-Origin";

    [Test]
    public async Task Preflight_FromConfiguredOrigin_ReturnsAllowedOrigin()
    {
        // Arrange
        using var request = CreatePreflight(ConfiguredOrigin);

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(GetAllowOrigin(response), Is.EqualTo(ConfiguredOrigin));
        Assert.That(response.Headers.Contains("Access-Control-Allow-Credentials"), Is.False);
    }

    [Test]
    public async Task Preflight_FromUnknownOrigin_DoesNotAllowOrigin()
    {
        // Arrange
        using var request = CreatePreflight("https://evil.example.com");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetAllowOrigin(response), Is.Null);
    }

    [Test]
    public async Task Preflight_FromLocalOriginNotConfigured_DoesNotAllowOrigin()
    {
        // Arrange
        using var request = CreatePreflight(LocalOrigin);

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetAllowOrigin(response), Is.Null);
    }

    [Test]
    public async Task Get_WithoutToken_FromConfiguredOrigin_ReturnsUnauthorizedWithCorsHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/health");
        request.Headers.Add("Origin", ConfiguredOrigin);

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(GetAllowOrigin(response), Is.EqualTo(ConfiguredOrigin));
    }

    [Test]
    public async Task Preflight_FromOriginAddedByConfiguration_ReturnsAllowedOrigin()
    {
        // Arrange — same override used by compose.yml (Cors__AllowedOrigins__0).
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, cfg) =>
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Cors:AllowedOrigins:0"] = LocalOrigin,
                })));
        using var client = factory.CreateClient();
        using var localRequest = CreatePreflight(LocalOrigin);
        using var configuredRequest = CreatePreflight(ConfiguredOrigin);

        // Act
        using var localResponse = await client.SendAsync(localRequest);
        using var configuredResponse = await client.SendAsync(configuredRequest);

        // Assert
        Assert.That(GetAllowOrigin(localResponse), Is.EqualTo(LocalOrigin));
        Assert.That(GetAllowOrigin(configuredResponse), Is.Null);
    }

    [Test]
    public void Startup_WithInvalidOrigin_FailsFast()
    {
        // Arrange
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, cfg) =>
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Cors:AllowedOrigins:0"] = "*",
                })));

        // Act / Assert
        Assert.That(() => factory.CreateClient(), Throws.TypeOf<OptionsValidationException>());
    }

    private static HttpRequestMessage CreatePreflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/health");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return request;
    }

    private static string? GetAllowOrigin(HttpResponseMessage response) =>
        response.Headers.TryGetValues(AllowOriginHeader, out var values) ? values.Single() : null;
}
