namespace Chat.Bot.Service;

public sealed class BotIdentity
{
    public Guid UserId { get; set; }

    public string Username { get; set; } = "chatbot";

    public string DisplayName { get; set; } = "Chat Bot";

    public bool IsReady => UserId != Guid.Empty;
}
