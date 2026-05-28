using System.Security.Claims;
using System.Text.Json;
using Chat.Contracts;

namespace Chat.Tests;

public sealed class ContractsTests
{
    [Fact]
    public void PasswordHashing_RoundTrip_Works()
    {
        var hash = PasswordHashing.Hash("secret123");

        Assert.NotEqual("secret123", hash);
        Assert.True(PasswordHashing.Verify(hash, "secret123"));
        Assert.False(PasswordHashing.Verify(hash, "wrong-password"));
    }

    [Fact]
    public void TryGetUserId_ResolvesSubOrNameIdentifierClaim()
    {
        var userId = Guid.NewGuid();

        var fromSub = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(JwtClaimNames.UserId, userId.ToString())
        ]));
        Assert.True(fromSub.TryGetUserId(out var parsedFromSub));
        Assert.Equal(userId, parsedFromSub);

        var fromNameIdentifier = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString())
        ]));
        Assert.True(fromNameIdentifier.TryGetUserId(out var parsedFromNameIdentifier));
        Assert.Equal(userId, parsedFromNameIdentifier);
    }

    [Fact]
    public void MessagePublished_CanBeSerialized()
    {
        var payload = new MessagePublished(
            MessagingContracts.MessagePublishedEvent,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Alice",
            "general",
            "Hello world",
            DateTime.UtcNow,
            Guid.NewGuid());

        var json = JsonSerializer.Serialize(payload);

        Assert.Contains("message-published", json);
        Assert.Contains("Alice", json);
    }
}
