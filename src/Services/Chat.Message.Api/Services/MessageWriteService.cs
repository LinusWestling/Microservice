using Chat.Contracts;
using Chat.Message.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Chat.Message.Api.Services;

public sealed class MessageWriteService(
    MessageDbContext dbContext,
    UserProfileLookupClient userProfileLookupClient,
    RabbitMqPublisher rabbitMqPublisher)
{
    public async Task<MessageEntity> CreateAndPublishAsync(
        Guid senderId,
        string senderName,
        string? room,
        string content,
        bool resolveDisplayNameFromGrpc,
        CancellationToken cancellationToken)
    {
        if (resolveDisplayNameFromGrpc)
        {
            var grpcDisplayName = await userProfileLookupClient.GetDisplayNameAsync(senderId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(grpcDisplayName))
            {
                senderName = grpcDisplayName;
            }
        }

        var normalizedRoom = string.IsNullOrWhiteSpace(room) ? "general" : room.Trim();
        var normalizedContent = content.Trim();

        if (string.IsNullOrWhiteSpace(normalizedContent))
        {
            throw new ArgumentException("Message content is required.", nameof(content));
        }

        var entity = new MessageEntity
        {
            Id = Guid.NewGuid(),
            SenderId = senderId,
            SenderNameSnapshot = senderName,
            Room = normalizedRoom,
            Content = normalizedContent,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Messages.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var messagePublished = new MessagePublished(
            MessagingContracts.MessagePublishedEvent,
            entity.Id,
            entity.SenderId,
            entity.SenderNameSnapshot,
            entity.Room,
            entity.Content,
            entity.CreatedAtUtc,
            Guid.NewGuid());

        await rabbitMqPublisher.PublishMessagePublishedAsync(messagePublished, cancellationToken);

        return entity;
    }
}
