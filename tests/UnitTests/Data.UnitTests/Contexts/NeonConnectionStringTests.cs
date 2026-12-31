using Data.Contexts;
using Npgsql;

namespace Data.UnitTests.Contexts;

/// <remarks>All credentials below are fake, test-only values.</remarks>
[TestFixture]
public sealed class NeonConnectionStringTests
{
    private static NpgsqlConnectionStringBuilder Parse(string? connectionString) => new(connectionString);

    [Test]
    public void Normalize_NeonPostgresqlUri_ProducesKeyValueWithSslRequire()
    {
        // Arrange
        const string uri = "postgresql://neon_owner:secretpw@ep-test-pooler.sa-east-1.aws.neon.tech/neondb?sslmode=require";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(uri));

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(builder.Host, Is.EqualTo("ep-test-pooler.sa-east-1.aws.neon.tech"));
            Assert.That(builder.Port, Is.EqualTo(5432), "default port when the URI omits it");
            Assert.That(builder.Database, Is.EqualTo("neondb"));
            Assert.That(builder.Username, Is.EqualTo("neon_owner"));
            Assert.That(builder.Password, Is.EqualTo("secretpw"));
            Assert.That(builder.SslMode, Is.EqualTo(SslMode.Require));
        }
    }

    [TestCase("postgres://user:pass@host.example.com:6543/db")]
    [TestCase("POSTGRESQL://user:pass@host.example.com:6543/db")]
    public void Normalize_PostgresSchemeAnyCase_IsConvertedWithExplicitPort(string uri)
    {
        // Act
        var builder = Parse(NeonConnectionString.Normalize(uri));

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(builder.Host, Is.EqualTo("host.example.com"));
            Assert.That(builder.Port, Is.EqualTo(6543));
            Assert.That(builder.Database, Is.EqualTo("db"));
            Assert.That(builder.SslMode, Is.EqualTo(SslMode.Require));
        }
    }

    [Test]
    public void Normalize_PercentEncodedCredentials_AreDecoded()
    {
        // Arrange
        const string uri = "postgresql://us%40er:p%40ss@host/db";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(uri));

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(builder.Username, Is.EqualTo("us@er"));
            Assert.That(builder.Password, Is.EqualTo("p@ss"));
        }
    }

    [Test]
    public void Normalize_UriWithoutPassword_LeavesPasswordEmpty()
    {
        // Arrange
        const string uri = "postgresql://only_user@host/db";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(uri));

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(builder.Username, Is.EqualTo("only_user"));
            Assert.That(builder.Password, Is.Null.Or.Empty);
        }
    }

    [Test]
    public void Normalize_KeyValueStringWithoutSslMode_EnforcesSslRequire()
    {
        // Arrange
        const string keyValue = "Host=prod-host;Database=bills;Username=postgres;Password=postgres";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(keyValue));

        // Assert
        Assert.That(builder.SslMode, Is.EqualTo(SslMode.Require));
    }

    [TestCase(SslMode.Allow)]
    [TestCase(SslMode.Prefer)]
    public void Normalize_KeyValueStringWithWeakerSslMode_IsBumpedToRequire(SslMode weakerMode)
    {
        // Arrange
        var keyValue = $"Host=prod-host;Database=bills;Username=postgres;Password=postgres;Ssl Mode={weakerMode}";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(keyValue));

        // Assert
        Assert.That(builder.SslMode, Is.EqualTo(SslMode.Require));
    }

    [TestCase(SslMode.VerifyCA)]
    [TestCase(SslMode.VerifyFull)]
    public void Normalize_KeyValueStringWithStrongerSslMode_IsReturnedUnchanged(SslMode strongerMode)
    {
        // Arrange
        var keyValue = $"Host=prod-host;Database=bills;Username=postgres;Password=postgres;Ssl Mode={strongerMode}";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(keyValue));

        // Assert
        Assert.That(builder.SslMode, Is.EqualTo(strongerMode));
    }

    [Test]
    public void Normalize_KeyValueStringWithExplicitSslModeDisable_IsReturnedUnchanged()
    {
        // Arrange — local Postgres without TLS must keep working via an explicit opt-out
        const string keyValue = "Host=localhost;Database=bills;Username=postgres;Password=postgres;Ssl Mode=Disable";

        // Act
        var builder = Parse(NeonConnectionString.Normalize(keyValue));

        // Assert
        Assert.That(builder.SslMode, Is.EqualTo(SslMode.Disable));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Normalize_NullOrWhitespace_IsReturnedUnchanged(string? input) =>
        Assert.That(NeonConnectionString.Normalize(input), Is.EqualTo(input));
}
