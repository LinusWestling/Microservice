using Grpc.Net.Client;
using Chat.User.Grpc;

namespace Chat.Message.Api.Services;

public sealed class UserProfileLookupClient(IConfiguration configuration)
{
    private readonly string _grpcAddress = configuration["USER_GRPC_ADDRESS"] ?? "http://localhost:50051";

    public async Task<string?> GetDisplayNameAsync(Guid userId, CancellationToken cancellationToken)
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

        using var channel = GrpcChannel.ForAddress(_grpcAddress);
        var client = new UserProfileService.UserProfileServiceClient(channel);
        try
        {
            var response = await client.GetUserProfileAsync(new UserProfileRequest
            {
                UserId = userId.ToString()
            }, cancellationToken: cancellationToken);

            return string.IsNullOrWhiteSpace(response.DisplayName) ? null : response.DisplayName;
        }
        catch
        {
            return null;
        }
    }
}
