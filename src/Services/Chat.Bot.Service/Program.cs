using Chat.Bot.Service;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient("user-service", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["USER_SERVICE_BASE_URL"] ?? "http://localhost:8002");
});

builder.Services.AddHttpClient("message-service", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["MESSAGE_SERVICE_BASE_URL"] ?? "http://localhost:8003");
});

builder.Services.AddSingleton<BotIdentity>();
builder.Services.AddHostedService<BotWorker>();

var host = builder.Build();
host.Run();
