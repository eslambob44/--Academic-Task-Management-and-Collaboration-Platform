using Business_Layer.Constants;
using Microsoft.AspNetCore.Authorization;

namespace api_layer.Authorization;

public class clsNotDeletedHandler : AuthorizationHandler<clsNotDeletedRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        clsNotDeletedRequirement requirement)
    {
        var value = context.User.FindFirst(clsTokenClaims.IsDeleted)?.Value;

        if (bool.TryParse(value, out var isDeleted) && !isDeleted)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
