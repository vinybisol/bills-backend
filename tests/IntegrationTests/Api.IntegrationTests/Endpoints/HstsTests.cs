namespace Api.IntegrationTests.Endpoints;

/// <summary>
/// Integration tests for HSTS: the header is sent only on HTTPS requests to non-loopback hosts,
/// including HTTPS terminated by the App Service front end (<c>X-Forwarded-Proto</c>).
/// </summary>
[TestFixture]
public sealed class HstsTests : IntegrationTestBase
{
    private const string HstsHeader = "Strict-Transport-Security";
    private const string ExpectedHsts = "max-age=31536000; includeSubDomains";
    private const string PublicHost = "api.example.com";

    [Test]
    public async Task Get_OverHttpsOnPublicHost_ReturnsHstsHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://{PublicHost}/api/v1/health");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetHsts(response), Is.EqualTo(ExpectedHsts));
    }

    [Test]
    public async Task Get_OverHttpWithForwardedHttps_ReturnsHstsHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://{PublicHost}/api/v1/health");
        request.Headers.Add("X-Forwarded-Proto", "https");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetHsts(response), Is.EqualTo(ExpectedHsts));
    }

    [Test]
    public async Task Get_OverHttp_DoesNotReturnHstsHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://{PublicHost}/api/v1/health");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetHsts(response), Is.Null);
    }

    [Test]
    public async Task Get_OverHttpsOnLocalhost_DoesNotReturnHstsHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://localhost/api/v1/health");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(GetHsts(response), Is.Null);
    }

    private static string? GetHsts(HttpResponseMessage response) =>
        response.Headers.TryGetValues(HstsHeader, out var values) ? values.Single() : null;
}
