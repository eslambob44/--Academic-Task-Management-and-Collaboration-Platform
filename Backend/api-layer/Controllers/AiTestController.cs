using System;
using System.IO;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/ai-test")]
public class AiTestController : ControllerBase
{
    private readonly IAiService _aiService;

    public AiTestController(IAiService aiService)
    {
        _aiService = aiService;
    }

    [HttpPost("test-chat")]
    public async Task<IActionResult> TestChat()
    {
        try
        {
            // Start a session with flash model
            var sessionId = await _aiService.StartSessionAsync("flash", "You are a helpful assistant.");

            // Send first message
            var response1 = await _aiService.SendMessageAsync(sessionId, "Hi, how are you?");

            // Send second message with a dummy file
            var dummyFileContent = System.Text.Encoding.UTF8.GetBytes("This is a test file content for AI analysis.");
            using var stream = new MemoryStream(dummyFileContent);
            var response2 = await _aiService.SendMessageAsync(sessionId, "Please analyze this file content.", 
                new (Stream Content, string MimeType, string? FileName)[] { (stream, "text/plain", "test.txt") });

            // End session
            await _aiService.EndSessionAsync(sessionId);

            return Ok(new
            {
                SessionId = sessionId,
                Response1 = response1,
                Response2 = response2,
                Success = true
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace });
        }
    }

    [HttpPost("test-file-upload")]
    public async Task<IActionResult> TestFileUpload()
    {
        try
        {
            var dummyFileContent = System.Text.Encoding.UTF8.GetBytes("Test file content for upload.");
            using var stream = new MemoryStream(dummyFileContent);
            var fileUri = await _aiService.UploadFileAsync(stream, "text/plain", "test-upload.txt");

            return Ok(new { FileUri = fileUri, Success = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace });
        }
    }
}