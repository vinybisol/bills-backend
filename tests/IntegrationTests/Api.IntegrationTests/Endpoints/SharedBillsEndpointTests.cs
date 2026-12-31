using System.Net;
using System.Net.Http.Json;
using Api.Contracts;
using Api.IntegrationTests.TestSupport;
using Application.Abstractions.Services;
using Application.DTOs.Services;
using Application.DTOs.Services.PesonAccess;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Endpoints;

[TestFixture]
public sealed class SharedBillsEndpointTests : IntegrationTestBase
{
    private const string URL = "/api/v1/bills/shared";

    [SetUp]
    public void Setup()
    {
    }

    [TestCase("POST")]
    [TestCase("PATCH")]
    [TestCase("PUT")]
    [TestCase("DELETE")]
    public async Task GetSharedBills_WithoutToken_ReturnUnauthorized(string method)
    {
        // Arrange
        using var request = new HttpRequestMessage(new HttpMethod(method), $"{URL}");

        // Act
        using var response = await Client.SendAsync(request);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
    }

    [TestCaseSource(typeof(InvalidStrings), nameof(InvalidStrings.Cases))]
    public async Task GetSharedBills_WithoutTokenOnParameters_ReturnUnauthorized(string token)
    {
        // Arrange
        using var client = CreateAuthenticatedClient();

        // Act
        using var response = await GetWithShareTokenAsync(client, token);

        // Assert
        await ProblemAssertions.AssertValidationProblemAsync(response, "Error.Validation");
    }

    [Test]
    public async Task GetSharedBills_WithValidToken_ReturnSharedBills()
    {
        // Arrange               
        using var client = CreateAuthenticatedClient();
        var person = await CreatePersonAsync(client);
        var timeProvider = Factory.Services.GetRequiredService<TimeProvider>();
        var expiresAt = timeProvider.GetUtcNow().AddMinutes(10);
        using var tokenRes = await client.PostAsJsonAsync("/api/v1/persons/access-links", new CreateAccessLinkRequest(person.Id, expiresAt));
        Assert.That(tokenRes.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var tokenBody = await tokenRes.Content.ReadFromJsonAsync<CreatePesonAccessLinkDto>();
        Assert.That(tokenBody, Is.Not.Null);

        // Act
        using var response = await GetWithShareTokenAsync(client, tokenBody.Token);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var bills = await response.Content.ReadFromJsonAsync<ReceivablesMonthDto>();
        Assert.That(bills, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            var year = timeProvider.GetUtcNow().Year;
            Assert.That(bills.Year, Is.EqualTo(year));
            var month = timeProvider.GetUtcNow().Month;
            Assert.That(bills.Month, Is.EqualTo(month));
        }
    }

    [TestCase("a.b")]
    [TestCase("e30.zz")]
    [TestCase("e30.00")]
    public async Task GetSharedBills_MalformedToken_ReturnsBadRequest(string token)
    {
        // Act
        using var response = await GetWithShareTokenAsync(Client, token);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task GetSharedBills_ExpiredToken_ReturnsForbidden()
    {
        // Arrange
        var tokenService = Factory.Services.GetRequiredService<ISharedPagesTokenService>();
        var timeProvider = Factory.Services.GetRequiredService<TimeProvider>();
        var token = tokenService.Issue(1, timeProvider.GetUtcNow().AddMinutes(-1)).Value.Token;

        // Act
        using var response = await GetWithShareTokenAsync(Client, token);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task GetSharedBills_RevokedToken_ReturnsForbidden()
    {
        // Arrange
        using var client = CreateAuthenticatedClient();
        var person = await CreatePersonAsync(client);
        var token = await CreateTokenAsync(client, person.Id);
        using var linksRes = await client.GetAsync("/api/v1/persons/access-links");
        var links = await linksRes.Content.ReadFromJsonAsync<List<PesonAccessLinkDto>>();
        Assert.That(links, Is.Not.Null.And.Count.EqualTo(1));
        using var revokeRes = await client.PutAsync($"/api/v1/persons/access-links/{links![0].Id}/revoke", null);
        Assert.That(revokeRes.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // Act
        using var response = await GetWithShareTokenAsync(Client, token);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task GetSharedBills_ValidTokenWithoutAuthentication_ReturnsOk()
    {
        // Arrange
        using var client = CreateAuthenticatedClient();
        var person = await CreatePersonAsync(client);
        var token = await CreateTokenAsync(client, person.Id);

        // Act
        using var response = await GetWithShareTokenAsync(Client, token);

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>Sends a GET to <see cref="URL"/> carrying the share token in the <c>X-Share-Token</c> header.</summary>
    private static async Task<HttpResponseMessage> GetWithShareTokenAsync(HttpClient client, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, URL);
        if (token is not null)
            request.Headers.Add("X-Share-Token", token);

        return await client.SendAsync(request);
    }

    private static async Task<string> CreateTokenAsync(HttpClient client, long personId)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/persons/access-links", new CreateAccessLinkRequest(personId, null));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await response.Content.ReadFromJsonAsync<CreatePesonAccessLinkDto>();
        Assert.That(body, Is.Not.Null);
        return body!.Token;
    }

    private static async Task<PersonDto> CreatePersonAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/persons", new CreatePersonRequest($"Person {Guid.NewGuid():N}"));
        var body = await response.Content.ReadFromJsonAsync<PersonDto>();
        Assert.That(body, Is.Not.Null);
        return body!;
    }
}
