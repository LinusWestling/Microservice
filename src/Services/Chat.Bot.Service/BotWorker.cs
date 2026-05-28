using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Chat.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Chat.Bot.Service;

public sealed class BotWorker(
    ILogger<BotWorker> logger,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    BotIdentity botIdentity) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await EnsureBotUserExistsAsync(stoppingToken);

        var rabbitUrl = configuration["RABBITMQ_URL"] ?? "amqp://guest:guest@localhost:5672/";
        var factory = new ConnectionFactory { Uri = new Uri(rabbitUrl) };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingContracts.ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: "bot.message-published",
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: "bot.message-published",
            exchange: MessagingContracts.ExchangeName,
            routingKey: MessagingContracts.RoutingKey,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var payload = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                var messagePublished = JsonSerializer.Deserialize<MessagePublished>(payload, JsonOptions);

                if (messagePublished is null)
                {
                    logger.LogWarning("Received message-published event with empty payload.");
                    return;
                }

                await HandleMessagePublishedAsync(messagePublished, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to handle message-published event.");
            }
            finally
            {
                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: "bot.message-published",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "Bot is listening for {EventType} on queue bot.message-published.",
            MessagingContracts.MessagePublishedEvent);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task EnsureBotUserExistsAsync(CancellationToken cancellationToken)
    {
        botIdentity.Username = configuration["BOT_USERNAME"] ?? "chatbot";
        botIdentity.DisplayName = configuration["BOT_DISPLAY_NAME"] ?? "Chat Bot";
        var password = configuration["BOT_PASSWORD"] ?? "bot-password-change-me";

        var userClient = httpClientFactory.CreateClient("user-service");
        var lookupResponse = await userClient.GetAsync(
            $"/internal/users/by-username/{Uri.EscapeDataString(botIdentity.Username)}",
            cancellationToken);

        if (lookupResponse.IsSuccessStatusCode)
        {
            var existingUser = await lookupResponse.Content.ReadFromJsonAsync<InternalUserLookupResponse>(cancellationToken);
            if (existingUser is not null)
            {
                botIdentity.UserId = existingUser.Id;
                logger.LogInformation("Using existing bot user {Username} ({UserId}).", botIdentity.Username, botIdentity.UserId);
                return;
            }
        }

        var createResponse = await userClient.PostAsJsonAsync(
            "/users",
            new CreateUserRequest(botIdentity.Username, botIdentity.DisplayName, password),
            cancellationToken);

        createResponse.EnsureSuccessStatusCode();
        var createdUser = await createResponse.Content.ReadFromJsonAsync<UserResponse>(cancellationToken)
                          ?? throw new InvalidOperationException("Bot user creation returned no payload.");

        botIdentity.UserId = createdUser.Id;
        logger.LogInformation("Created bot user {Username} ({UserId}).", botIdentity.Username, botIdentity.UserId);
    }

    private async Task HandleMessagePublishedAsync(MessagePublished messagePublished, CancellationToken cancellationToken)
    {
        if (!botIdentity.IsReady)
        {
            logger.LogWarning("Bot user is not ready; skipping event {MessageId}.", messagePublished.MessageId);
            return;
        }

        if (messagePublished.SenderId == botIdentity.UserId)
        {
            return;
        }

        if (!ShouldReply(messagePublished.Content))
        {
            return;
        }

        var reply = BuildReply(messagePublished.SenderName, messagePublished.Content);
        await PostBotMessageAsync(messagePublished.Room, reply, cancellationToken);

        logger.LogInformation(
            "Bot replied in room {Room} to message {MessageId} from {SenderName}.",
            messagePublished.Room,
            messagePublished.MessageId,
            messagePublished.SenderName);
    }

    private static readonly char[] TokenSeparators = { ' ', '\t', '\n', '\r', '.', ',', '!', '?' };

    private static bool ShouldReply(string content)
    {
        var tokens = content.ToLowerInvariant().Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        return tokens.Any(t => t is "hello" or "hej" or "hi");
    }

    private static string BuildReply(string senderName, string originalContent)
    {
        var trimmed = originalContent.Trim();
        if (trimmed.EndsWith('?'))
        {
            return $"Hi {senderName}! I am the chat bot. I heard your question: \"{trimmed}\"";
        }

        return $"Hi {senderName}! I am the chat bot. Thanks for saying: \"{trimmed}\"";
    }

    private async Task PostBotMessageAsync(string room, string content, CancellationToken cancellationToken)
    {
        var messageClient = httpClientFactory.CreateClient("message-service");
        var request = new HttpRequestMessage(HttpMethod.Post, "/internal/bot-messages")
        {
            Content = JsonContent.Create(new CreateMessageRequest(content, room))
        };

        request.Headers.Add("X-Internal-Caller", "bot-service");
        request.Headers.Add("X-User-Id", botIdentity.UserId.ToString());
        request.Headers.Add("X-Display-Name", botIdentity.DisplayName);

        var response = await messageClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
