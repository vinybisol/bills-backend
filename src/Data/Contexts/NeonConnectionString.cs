using Npgsql;

namespace Data.Contexts;

/// <summary>
/// Normalizes a PostgreSQL connection string into the key-value form expected by Npgsql and
/// makes sure SSL/TLS is required unless the caller explicitly opted out.
/// </summary>
/// <remarks>
/// Neon's dashboard hands out URI-style connection strings
/// (<c>postgresql://user:pass@host/db?sslmode=require</c>), which Npgsql cannot parse.
/// This helper converts those URIs into the ADO.NET key-value format and enforces
/// <c>SSL Mode=Require</c>.
/// Already key-value strings are also parsed and, unless <c>SSL Mode</c> is Require/VerifyCA/
/// VerifyFull, bumped up to <c>Require</c> — except when the connection string explicitly sets
/// <c>SSL Mode=Disable</c> (the documented, intentional opt-out for local/no-TLS PostgreSQL, e.g.
/// in <c>compose.yml</c>), which is left untouched.
/// </remarks>
public static class NeonConnectionString
{
    /// <summary>
    /// Converts a URI-style PostgreSQL connection string to Npgsql key-value form, or enforces
    /// SSL on an already key-value connection string.
    /// </summary>
    /// <param name="connectionString">The configured connection string, in either URI or key-value form.</param>
    /// <returns>
    /// An Npgsql-compatible key-value connection string with SSL enforced (unless explicitly
    /// disabled or already at Require/VerifyCA/VerifyFull). The input is returned unchanged when
    /// it is <see langword="null"/>, empty, or only whitespace.
    /// </returns>
    public static string? Normalize(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var isUri =
            connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

        if (!isUri)
        {
            return EnforceSsl(connectionString);
        }

        var uri = new Uri(connectionString);
        var userInfo = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = SslMode.Require,
        };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Parses a key-value connection string and bumps <c>SSL Mode</c> up to <see cref="SslMode.Require"/>
    /// when it is below that (missing, <see cref="SslMode.Disable"/>, <see cref="SslMode.Allow"/> or
    /// <see cref="SslMode.Prefer"/>) — unless the caller explicitly set <c>SSL Mode=Disable</c>, which is
    /// the intentional opt-out for environments without TLS (e.g. local PostgreSQL). Stronger modes
    /// (<see cref="SslMode.VerifyCA"/>/<see cref="SslMode.VerifyFull"/>) are left untouched.
    /// </summary>
    private static string EnforceSsl(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var explicitlyDisabled = builder.ContainsKey("SSL Mode") && builder.SslMode == SslMode.Disable;

        if (builder.SslMode < SslMode.Require && !explicitlyDisabled)
        {
            builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }
}
