namespace Chat.Message.Api.Data;

public sealed class MessageEntity
{
    public Guid Id { get; set; }

    public Guid SenderId { get; set; }

    public string SenderNameSnapshot { get; set; } = string.Empty;

    public string Room { get; set; } = "general";

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
