using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Chat.User.Api.Data;
using Chat.User.Grpc;

namespace Chat.User.Api.Grpc;

public sealed class UserProfileGrpcService(UserDbContext dbContext) : UserProfileService.UserProfileServiceBase
{
    public override async Task<UserProfileResponse> GetUserProfile(UserProfileRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.UserId, out var userId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid user id."));
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, context.CancellationToken);

        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "User not found."));
        }

        return new UserProfileResponse
        {
            Id = user.Id.ToString(),
            Username = user.Username,
            DisplayName = user.DisplayName
        };
    }
}
