using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Options;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services;

public sealed class clsGeminiService : IAiService
{
    private readonly clsGeminiSettings _settings;
    private readonly Client _client;
    private readonly ConcurrentDictionary<string, (List<Content> History, string ModelName)> _sessions = new();
    private readonly ILogger<clsGeminiService> _logger;

    public clsGeminiService(IOptions<clsGeminiSettings> settings, ILogger<clsGeminiService> logger)
    {
        _settings = settings.Value;
        _logger = logger;

        if (string.IsNullOrWhiteSpace(_settings.GeminiApiKey))
        {
            throw new InvalidOperationException("Missing required Gemini setting: GeminiApiKey.");
        }

        _client = new Client(apiKey: _settings.GeminiApiKey);
    }

    public async Task<string> StartSessionAsync(string modelName, string? systemInstruction = null, CancellationToken cancellationToken = default)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var history = new List<Content>();

        if (!string.IsNullOrWhiteSpace(systemInstruction))
        {
            history.Add(new Content
            {
                Role = "user",
                Parts = new List<Part> { new Part { Text = systemInstruction } }
            });
            history.Add(new Content
            {
                Role = "model",
                Parts = new List<Part> { new Part { Text = "Understood. I'll follow those instructions." } }
            });
        }

        _sessions.TryAdd(sessionId, (history, modelName));
        return sessionId;
    }

    public async Task<string> SendMessageAsync(string sessionId, string text, IEnumerable<(Stream Content, string MimeType, string? FileName)>? files = null, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            throw new InvalidOperationException($"Session '{sessionId}' not found or expired.");
        }

        var (history, modelName) = session;

        var parts = await PrepareMessagePartsAsync(text, files, cancellationToken);
        var userContent = new Content
        {
            Role = "user",
            Parts = parts
        };

        var responseText = await SendCoreAsync(history, modelName, userContent, cancellationToken);

        history.Add(userContent);
        history.Add(new Content
        {
            Role = "model",
            Parts = new List<Part> { new Part { Text = responseText } }
        });

        return responseText;
    }

    public async Task<string> SendMessageUntilSuccessAsync(string sessionId, string text, IEnumerable<(Stream Content, string MimeType, string? FileName)>? files = null, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            throw new InvalidOperationException($"Session '{sessionId}' not found or expired.");
        }

        var (history, modelName) = session;

        var parts = await PrepareMessagePartsAsync(text, files, cancellationToken);
        var userContent = new Content
        {
            Role = "user",
            Parts = parts
        };

        var rateLimitAttempts = 0;
        var demandAttempts = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var responseText = await SendCoreAsync(history, modelName, userContent, cancellationToken);

                history.Add(userContent);
                history.Add(new Content
                {
                    Role = "model",
                    Parts = new List<Part> { new Part { Text = responseText } }
                });

                return responseText;
            }
            catch (ApiException ex) when (IsRateLimitOrQuota(ex))
            {
                rateLimitAttempts++;
                if (rateLimitAttempts >= _settings.MaxRateLimitAttempts)
                {
                    _logger.LogError(ex, "Rate limit/quota exceeded after {MaxAttempts} attempts for session {SessionId}", _settings.MaxRateLimitAttempts, sessionId);
                    throw;
                }

                var delayMs = CalculateDelay(_settings.RetryDelayBaseMs, rateLimitAttempts);
                _logger.LogWarning(ex, "Rate limit/quota hit (attempt {Attempt}/{MaxAttempts}). Waiting {DelayMs}ms before retry. Session: {SessionId}", rateLimitAttempts, _settings.MaxRateLimitAttempts, delayMs, sessionId);
                await Task.Delay(delayMs, cancellationToken);
            }
            catch (ApiException ex) when (IsExceededDemand(ex))
            {
                demandAttempts++;
                var delayMs = CalculateDelay(_settings.RetryDelayBaseMs, Math.Min(demandAttempts, 10));
                _logger.LogWarning(ex, "Exceeded demand/overloaded (attempt {Attempt}). Waiting {DelayMs}ms before retry. Session: {SessionId}", demandAttempts, delayMs, sessionId);
                await Task.Delay(delayMs, cancellationToken);
            }
        }
    }

    public async Task EndSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        _sessions.TryRemove(sessionId, out _);
        await Task.CompletedTask;
    }

    public async Task<string> UploadFileAsync(Stream content, string mimeType, string? fileName = null, CancellationToken cancellationToken = default)
    {
        if (content == null || content.Length == 0)
        {
            throw new ArgumentException("File content cannot be null or empty.", nameof(content));
        }

        var fileBytes = await ReadStreamAsync(content, cancellationToken);
        var file = await _client.Files.UploadAsync(bytes: fileBytes, fileName: SanitizeFileNameForUpload(fileName), cancellationToken: cancellationToken);
        return file.Uri;
    }

    private async Task<List<Part>> PrepareMessagePartsAsync(string text, IEnumerable<(Stream Content, string MimeType, string? FileName)>? files, CancellationToken cancellationToken)
    {
        var parts = new List<Part> { new Part { Text = text } };

        if (files != null)
        {
            foreach (var (content, mimeType, fileName) in files)
            {
                if (content == null || content.Length == 0)
                    continue;

                var fileBytes = await ReadStreamAsync(content, cancellationToken);
                var uploadConfig = new UploadFileConfig
                {
                    MimeType = mimeType
                };
                var uploadedFile = await _client.Files.UploadAsync(bytes: fileBytes, config: uploadConfig, fileName: SanitizeFileNameForUpload(fileName), cancellationToken: cancellationToken);
                parts.Add(new Part
                {
                    FileData = new FileData
                    {
                        FileUri = uploadedFile.Uri,
                        MimeType = mimeType
                    }
                });
            }
        }

        return parts;
    }

    private async Task<string> SendCoreAsync(List<Content> history, string modelName, Content userContent, CancellationToken cancellationToken)
    {
        var resolvedModelName = ResolveModelName(modelName);
        var config = new GenerateContentConfig
        {
            Temperature = _settings.Temperature,
            MaxOutputTokens = _settings.MaxOutputTokens
        };

        var contents = new List<Content>(history) { userContent };

        var response = await _client.Models.GenerateContentAsync(
            model: resolvedModelName,
            contents: contents,
            config: config,
            cancellationToken: cancellationToken);

        return response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text ?? string.Empty;
    }

    private static bool IsRateLimitOrQuota(ApiException ex)
    {
        return ex.StatusCode == 429 && !IsExceededDemand(ex);
    }

    private static bool IsExceededDemand(ApiException ex)
    {
        if (ex.StatusCode == 503)
            return true;

        if (ex.StatusCode == 429)
        {
            var message = ex.Message?.ToLowerInvariant() ?? string.Empty;
            return message.Contains("overloaded") || message.Contains("exceeded demand") || message.Contains("server is too busy") || message.Contains("model is overloaded");
        }

        return false;
    }

    private static int CalculateDelay(int baseDelayMs, int attempt)
    {
        var delay = baseDelayMs * (1 << attempt);
        return Math.Min(delay, 60000);
    }

    private static async Task<byte[]> ReadStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream is MemoryStream ms)
        {
            return ms.ToArray();
        }

        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, cancellationToken);
        return memoryStream.ToArray();
    }

    private static string SanitizeFileNameForUpload(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return "upload";
        }

        var stem = SanitizeToAscii(Path.GetFileNameWithoutExtension(fileName));
        var extension = SanitizeToAscii(Path.GetExtension(fileName));

        if (stem.Length == 0)
        {
            stem = "upload";
        }

        return stem + extension;
    }

    private static string SanitizeToAscii(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            var isAllowed = character is (>= 'A' and <= 'Z')
                or (>= 'a' and <= 'z')
                or (>= '0' and <= '9')
                or '.'
                or '_'
                or '-';

            builder.Append(isAllowed ? character : '_');
        }

        return builder.ToString();
    }

    private string ResolveModelName(string modelName)
    {
        return modelName switch
        {
            "pro" or "gemini-3.1-pro-preview" => _settings.ProModel,
            "flash" or "gemini-3-flash-preview" => _settings.FlashModel,
            _ => throw new ArgumentException($"Unknown model: {modelName}. Use 'pro' or 'flash'.", nameof(modelName))
        };
    }
}