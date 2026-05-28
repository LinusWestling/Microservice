using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Chat.Contracts;

namespace Chat.Message.Api.Services;

public sealed class RabbitMqPublisher(IConfiguration configuration, ILogger<RabbitMqPublisher> logger)
{
    private readonly string _url = configuration["RABBITMQ_URL"] ?? "amqp://guest:guest@localhost:5672/";

    public async Task PublishMessagePublishedAsync(MessagePublished messagePublished, CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(_url)
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingContracts.ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(messagePublished));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: MessagingContracts.ExchangeName,
            routingKey: MessagingContracts.RoutingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        logger.LogInformation("Published {EventType} for message {MessageId}", messagePublished.EventType, messagePublished.MessageId);
    }
}
