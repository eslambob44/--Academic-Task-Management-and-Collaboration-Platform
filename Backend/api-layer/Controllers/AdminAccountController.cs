using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminAccountController : ControllerBase
{
    private readonly IAdminAccountService _adminAccountService;

    public AdminAccountController(IAdminAccountService adminAccountService)
    {
        _adminAccountService = adminAccountService;
    }

    [HttpPost("change-password")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid user is linked to this token."
            });
        }

        var result = await _adminAccountService.ChangePasswordAsync(
            userId,
            request.CurrentPassword,
            request.NewPassword);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(new { message = "Password changed successfully." });
    }
}
