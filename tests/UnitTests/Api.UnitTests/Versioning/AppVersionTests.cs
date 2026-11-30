using System.Reflection;
using System.Reflection.Emit;
using Api.Versioning;

namespace Api.UnitTests.Versioning;

[TestFixture]
public sealed class AppVersionTests
{
    [TestCase("0.2.0+e4f5a6b")]
    [TestCase("0.2.0-dev.15+a1b2c3d")]
    public void From_AssemblyWithInformationalVersion_ReturnsItUnchanged(string version)
    {
        // Arrange
        var assembly = AssemblyWith(version);

        // Act
        var result = AppVersion.From(assembly);

        // Assert
        Assert.That(result, Is.EqualTo(version));
    }

    [Test]
    public void From_AssemblyWithoutInformationalVersion_ReturnsUnknown()
    {
        // Arrange
        var assembly = AssemblyWith(informationalVersion: null);

        // Act
        var result = AppVersion.From(assembly);

        // Assert
        Assert.That(result, Is.EqualTo(AppVersion.Unknown));
    }

    [Test]
    public void From_AssemblyWithBlankInformationalVersion_ReturnsUnknown()
    {
        // Arrange
        var assembly = AssemblyWith(" ");

        // Act
        var result = AppVersion.From(assembly);

        // Assert
        Assert.That(result, Is.EqualTo(AppVersion.Unknown));
    }

    private static Assembly AssemblyWith(string? informationalVersion)
    {
        var attributes = informationalVersion is null
            ? []
            : new[]
            {
                new CustomAttributeBuilder(
                    typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!,
                    [informationalVersion]),
            };

        return AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName($"AppVersionTests_{Guid.NewGuid():N}"),
            AssemblyBuilderAccess.Run,
            attributes);
    }
}
