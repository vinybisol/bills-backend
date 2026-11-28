using System.ComponentModel.DataAnnotations;
using Api.Cors;

namespace Api.UnitTests.Cors;

[TestFixture]
public sealed class FrontendCorsOptionsTests
{
    [TestCase("https://bills-261c7.web.app")]
    [TestCase("http://localhost:4200")]
    [TestCase("HTTP://LOCALHOST:4200")]
    public void Validate_WithValidOrigin_Passes(string origin)
    {
        var options = new FrontendCorsOptions { AllowedOrigins = [origin] };

        Assert.That(TryValidate(options, out var errors), Is.True, string.Join("; ", errors));
    }

    [TestCase("*")]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase("localhost:4200")]
    [TestCase("http://localhost:4200/")]
    [TestCase("http://localhost:4200/app")]
    [TestCase("http://localhost:4200?x=1")]
    [TestCase("ftp://localhost")]
    [TestCase("https://*.web.app")]
    public void Validate_WithInvalidOrigin_Fails(string origin)
    {
        var options = new FrontendCorsOptions { AllowedOrigins = ["https://bills-261c7.web.app", origin] };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TryValidate(options, out var errors), Is.False);
            Assert.That(errors, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Validate_WithoutOrigins_Fails()
    {
        var options = new FrontendCorsOptions { AllowedOrigins = [] };

        Assert.That(TryValidate(options, out _), Is.False);
    }

    private static bool TryValidate(FrontendCorsOptions options, out List<ValidationResult> errors)
    {
        errors = [];
        return Validator.TryValidateObject(options, new ValidationContext(options), errors, validateAllProperties: true);
    }
}
