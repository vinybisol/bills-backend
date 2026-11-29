using Application.Services;
using Application.UnitTests.TestSupport;
using Domain.Abstractions;
using Domain.Infrastructures;
using Microsoft.Extensions.Options;

namespace Application.UnitTests.Services;

[TestFixture]
public sealed class SharedPagesTokenServiceTests
{
    private const long _personId = 10L;
    private static readonly DateTimeOffset _fixedNow = new(2026, 9, 7, 14, 0, 0, TimeSpan.Zero);

    private static SharedPagesTokenService CreateSut(DateTimeOffset now, string secret = "unit-test-secret") =>
        new(Options.Create(new SharedPagesOptions { Secret = secret }), new FixedTimeProvider(now));

    [Test]
    public void Validate_IssuedToken_ReturnsPayload()
    {
        // Arrange
        var sut = CreateSut(_fixedNow);
        var issued = sut.Issue(_personId, _fixedNow.AddDays(1)).Value;

        // Act
        var result = sut.Validate(issued.Token);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.PersonId, Is.EqualTo(_personId));
            Assert.That(result.Value.TokenId, Is.EqualTo(issued.TokenId));
        }
    }

    [TestCase("no-separator")]
    [TestCase("a.b.c")]
    [TestCase("!!!.00")]
    [TestCase("e30.zz")]
    [TestCase("e30.0")]
    [TestCase("e30.00")]
    public void Validate_MalformedToken_ReturnsValidationError(string token)
    {
        // Act
        var result = CreateSut(_fixedNow).Validate(token);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Validation));
        }
    }

    [Test]
    public void Validate_TokenSignedWithAnotherSecret_ReturnsValidationError()
    {
        // Arrange
        var token = CreateSut(_fixedNow, "another-secret").Issue(_personId, null).Value.Token;

        // Act
        var result = CreateSut(_fixedNow).Validate(token);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Validation));
        }
    }

    [Test]
    public void Validate_SignedPayloadIsNotValidJson_ReturnsValidationError()
    {
        // Arrange
        const string secret = "unit-test-secret";
        var payloadBytes = System.Text.Encoding.UTF8.GetBytes("not-json");
        var signature = Convert.ToHexStringLower(
            System.Security.Cryptography.HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret), payloadBytes));
        var token = $"{System.Buffers.Text.Base64Url.EncodeToString(payloadBytes)}.{signature}";

        // Act
        var result = CreateSut(_fixedNow, secret).Validate(token);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Validation));
        }
    }

    [Test]
    public void Validate_ExpiredToken_ReturnsForbidden()
    {
        // Arrange
        var token = CreateSut(_fixedNow).Issue(_personId, _fixedNow.AddMinutes(1)).Value.Token;

        // Act
        var result = CreateSut(_fixedNow.AddMinutes(2)).Validate(token);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        }
    }

    [Test]
    public void Validate_TokenWithoutExpiration_ReturnsPayload()
    {
        // Arrange
        var token = CreateSut(_fixedNow).Issue(_personId, null).Value.Token;

        // Act
        var result = CreateSut(_fixedNow.AddYears(5)).Validate(token);

        // Assert
        Assert.That(result.IsSuccess, Is.True);
    }
}
