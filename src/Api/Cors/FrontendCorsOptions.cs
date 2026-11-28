using System.ComponentModel.DataAnnotations;

namespace Api.Cors;

/// <summary>
/// Strongly-typed configuration for the CORS policy applied to browser clients (the frontend).
/// </summary>
/// <remarks>
/// Bound from the <c>Cors</c> configuration section. Only the listed origins may call the API
/// from a browser; there is no wildcard. Local environments add their own origin through
/// configuration (e.g. <c>Cors__AllowedOrigins__0=http://localhost:4200</c>) instead of
/// relaxing the policy in code.
/// </remarks>
public sealed class FrontendCorsOptions : IValidatableObject
{
    /// <summary>
    /// The name of the configuration section that binds to this options type.
    /// </summary>
    public const string SectionName = "Cors";

    /// <summary>
    /// The name of the CORS policy registered from these options.
    /// </summary>
    public const string PolicyName = "Frontend";

    /// <summary>
    /// Gets or sets the origins allowed to call the API from a browser.
    /// </summary>
    /// <value>
    /// Absolute <c>http</c>/<c>https</c> origins (<c>scheme://host[:port]</c>), without path,
    /// query, fragment or trailing slash.
    /// </value>
    [Required]
    [MinLength(1)]
    public string[] AllowedOrigins { get; set; } = [];

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var origin in AllowedOrigins)
        {
            if (!IsValidOrigin(origin))
            {
                yield return new ValidationResult(
                    $"'{origin}' is not a valid CORS origin. Use scheme://host[:port] (http or https), without wildcard, path or trailing slash.",
                    [nameof(AllowedOrigins)]);
            }
        }
    }

    private static bool IsValidOrigin(string? origin) =>
        !string.IsNullOrWhiteSpace(origin)
        && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase);
}
