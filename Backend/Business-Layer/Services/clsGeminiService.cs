using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Options;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services;

public sealed class clsGeminiService : IAiService
{
    private readonly clsGeminiSettings _settings;
    private readonly Client _client;
    private readonly ConcurrentDictionary<string, (List<Content> History, string ModelName)> _sessions = new();

    public clsGeminiService(IOptions<clsGeminiSettings> settings)
    {
        _settings = settings.Value;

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
                var uploadedFile = await _client.Files.UploadAsync(bytes: fileBytes, config: uploadConfig, fileName: fileName ?? "upload", cancellationToken: cancellationToken);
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

        var userContent = new Content
        {
            Role = "user",
            Parts = parts
        };

        history.Add(userContent);

        var resolvedModelName = ResolveModelName(modelName);
        var config = new GenerateContentConfig
        {
            Temperature = _settings.Temperature,
            MaxOutputTokens = _settings.MaxOutputTokens
        };

        var response = await _client.Models.GenerateContentAsync(
            model: resolvedModelName,
            contents: history,
            config: config,
            cancellationToken: cancellationToken);

        var responseText = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text ?? string.Empty;

        history.Add(new Content
        {
            Role = "model",
            Parts = new List<Part> { new Part { Text = responseText } }
        });

        return responseText;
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
        var file = await _client.Files.UploadAsync(bytes: fileBytes, fileName: fileName ?? "upload", cancellationToken: cancellationToken);
        return file.Uri;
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