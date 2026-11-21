using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace api_layer.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly IPasswordResetService _passwordResetService;

        public AuthController(IPasswordResetService passwordResetService)
        {
            _passwordResetService = passwordResetService;
        }

        [HttpPost("forgot-password")]
        [EnableRateLimiting("AuthPolicy")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var result = await _passwordResetService.RequestPasswordResetAsync(request.Email);

            if (!result.Succeeded)
            {
                return MapFailure(result);
            }

            return Ok(new { message = "If the email exists, a reset code has been sent." });
        }

        [HttpPost("verify-code")]
        [EnableRateLimiting("AuthPolicy")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> VerifyCode([FromBody] VerifyCodeRequest request)
        {
            var result = await _passwordResetService.VerifyCodeAsync(request.Email, request.Code);

            if (!result.Succeeded)
            {
                return MapFailure(result);
            }

            return Ok(new { message = "The code is valid." });
        }

        [HttpPost("reset-password")]
        [EnableRateLimiting("AuthPolicy")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var result = await _passwordResetService.ResetPasswordAsync(request.Email, request.Code, request.NewPassword);

            if (!result.Succeeded)
            {
                return MapFailure(result);
            }

            return Ok(new { message = "Password reset successfully." });
        }

        private IActionResult MapFailure(ResetResult result)
        {
            var body = new { errorCode = result.ErrorCode, description = result.Description };

            if (result.ErrorCode == "CooldownActive")
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, body);
            }

            return BadRequest(body);
        }
    }
}
