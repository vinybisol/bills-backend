using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Abstractions.Services;
using Application.DTOs.Factories;
using Application.DTOs.Services.PesonAccess;
using Domain.Abstractions;
using Domain.Infrastructures;
using Microsoft.Extensions.Options;

namespace Application.Services;

public class SharedPagesTokenService(
    IOptions<SharedPagesOptions> sharedPagesOptions,
    TimeProvider timeProvider) : ISharedPagesTokenService
{
    public Result<SharedPagesTokenDto> Issue(long personId, DateTimeOffset? expiresAt)
    {
        var secret = sharedPagesOptions.Value.Secret;
        var secretBytes = Encoding.UTF8.GetBytes(secret);

        var tokenId = Guid.NewGuid();
        var payload = new PesonAccessLinkTokenDto(personId, tokenId, expiresAt);

        var json = JsonSerializer.Serialize(payload);
        var jsonBytes = Encoding.UTF8.GetBytes(json);

        var hashBytes = HMACSHA256.HashData(secretBytes, jsonBytes);
        var signature = Convert.ToHexStringLower(hashBytes);

        var jsonForToken = Base64Url.EncodeToString(jsonBytes);
        var tokemFromUser = $"{jsonForToken}.{signature}";
        return new SharedPagesTokenDto(tokenId, tokemFromUser, expiresAt);
    }

    public Result<PesonAccessLinkTokenDto> Validate(string token)
    {
        var secret = sharedPagesOptions.Value.Secret;
        var secretBytes = Encoding.UTF8.GetBytes(secret);

        var parts = token.Split('.');
        if (parts.Length != 2)
            return InvalidFormat;

        var payload = parts[0];
        var signature = parts[1];

        if (!Base64Url.IsValid(payload, out _))
            return InvalidFormat;
        var payloadBytes = Base64Url.DecodeFromChars(payload);

        var signatureBytes = new byte[HMACSHA256.HashSizeInBytes];
        var hexStatus = Convert.FromHexString(signature, signatureBytes, out var charsConsumed, out var bytesWritten);
        if (hexStatus != OperationStatus.Done
            || charsConsumed != signature.Length
            || bytesWritten != signatureBytes.Length)
            return InvalidSignature;

        var expectedSignature = HMACSHA256.HashData(secretBytes, payloadBytes);
        if (!CryptographicOperations.FixedTimeEquals(signatureBytes, expectedSignature))
            return InvalidSignature;

        PesonAccessLinkTokenDto? pesonAccessLinkTokenDto;
        try
        {
            pesonAccessLinkTokenDto = JsonSerializer.Deserialize<PesonAccessLinkTokenDto>(payloadBytes);
        }
        catch (JsonException)
        {
            return InvalidFormat;
        }

        if (pesonAccessLinkTokenDto is null)
            return InvalidFormat;

        if (pesonAccessLinkTokenDto.ExpiresAt < timeProvider.GetUtcNow())
            return Error.Forbidden("Link de acesso expirado.");

        return pesonAccessLinkTokenDto;
    }

    private static Error InvalidFormat => Error.Validation("token is not a valid format");
    private static Error InvalidSignature => Error.Validation("token signature is invalid");
}
