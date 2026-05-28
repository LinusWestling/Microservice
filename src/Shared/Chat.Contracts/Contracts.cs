using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Chat.Contracts;

public static class JwtClaimNames
{
    public const string UserId = "sub";
    public const string Username = "username";
    public const string DisplayName = "displayName";
    public const string Role = "role";
}

public static class JwtClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal principal, out Guid userId)
    {
        var value = principal.FindFirstValue(JwtClaimNames.UserId)
                    ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}

public static class MessagingContracts
{
    public const string MessagePublishedEvent = "message-published";
    public const string ExchangeName = "chat.events";
    public const string RoutingKey = "message.published";
}

public static class PasswordHashing
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object DummyUser = new();

    public static string Hash(string password) => Hasher.HashPassword(DummyUser, password);

    public static bool Verify(string hash, string password)
    {
        var result = Hasher.VerifyHashedPassword(DummyUser, hash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string SecretKey { get; set; } = "dev-secret-change-me-at-least-32-bytes";

    public string Issuer { get; set; } = "chat-auth";

    public string Audience { get; set; } = "chat-bff";

    public int ExpirationMinutes { get; set; } = 60;
}

public sealed record CreateUserRequest(string Username, string DisplayName, string Password);

public sealed record UpdateUserRequest(string? Username, string? DisplayName, string? Password);

public sealed record UserResponse(Guid Id, string Username, string DisplayName, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public sealed record InternalUserLookupResponse(Guid Id, string Username, string DisplayName, string PasswordHash, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginUserResponse(Guid Id, string Username, string DisplayName);

public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresInSeconds, LoginUserResponse User);

public sealed record CreateMessageRequest(string Content, string? Room);

public sealed record MessageResponse(Guid Id, Guid SenderId, string SenderName, string Room, string Content, DateTime CreatedAtUtc);

public sealed record MessagePublished(
    string EventType,
    Guid MessageId,
    Guid SenderId,
    string SenderName,
    string Room,
    string Content,
    DateTime CreatedAtUtc,
    Guid TraceId);
