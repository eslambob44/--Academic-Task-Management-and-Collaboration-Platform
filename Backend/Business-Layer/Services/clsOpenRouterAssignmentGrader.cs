using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Business_Layer.Services;

public class clsOpenRouterAssignmentGrader : IAssignmentGrader
{
    private readonly HttpClient _httpClient;
    private readonly clsAiGradingSettings _settings;

    public clsOpenRouterAssignmentGrader(HttpClient httpClient, IOptions<clsAiGradingSettings> options)
    {
        _httpClient = httpClient;
        _settings = options.Value;
    }

    public async Task<GraderGradeResult> GradeAsync(GraderGradeRequest request, CancellationToken cancellationToken = default)
    {
        var apiKey = _settings.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("AiGrading:ApiKey is not configured.");
        }

        var baseUrl = _settings.BaseUrl ?? "https://openrouter.ai/api/v1";
        var model = _settings.Model ?? "meta/muse-ember-1.1:free";
        var pdfEngine = _settings.PdfEngine;
        var appName = _settings.AppName ?? "Academic Task Management Platform";
        var maxRetries = _settings.MaxRetries;
        var maxInputBytes = _settings.MaxInputBytesPerSubmission;
        var requestTimeoutSeconds = _settings.RequestTimeoutSeconds > 0 ? _settings.RequestTimeoutSeconds : 150;

        // Validate input size before building the request
        long totalBytes = 0;
        if (request.AnswerFile?.Content != null)
        {
            totalBytes += request.AnswerFile.Content.Length;
        }
        foreach (var file in request.Files)
        {
            if (file.Content != null)
            {
                totalBytes += file.Content.Length;
            }
        }
        if (totalBytes > maxInputBytes)
        {
            throw new InvalidOperationException($"Submission exceeds maximum allowed size of {maxInputBytes} bytes.");
        }

        var skippedFiles = new List<string>();
        var userContentParts = new List<object>();

        // Build the text part with assignment metadata
        var textBuilder = new StringBuilder();
        textBuilder.AppendLine($"Assignment: {request.AssignmentName}");
        if (!string.IsNullOrWhiteSpace(request.AssignmentDescription))
        {
            textBuilder.AppendLine($"Description: {request.AssignmentDescription}");
        }
        textBuilder.AppendLine($"Max Grade: {request.MaxGrade.ToString(CultureInfo.InvariantCulture)}");
        textBuilder.AppendLine($"Student: {request.StudentName}");
        if (!string.IsNullOrWhiteSpace(request.Instructions))
        {
            textBuilder.AppendLine($"Grading Instructions: {request.Instructions}");
        }

        // Process answer file first if present
        if (request.AnswerFile != null)
        {
            var answerFilePart = CreateFilePart(request.AnswerFile, skippedFiles);
            if (answerFilePart != null)
            {
                userContentParts.Add(answerFilePart);
            }
        }

        // Process submission files
        foreach (var file in request.Files)
        {
            var filePart = CreateFilePart(file, skippedFiles);
            if (filePart != null)
            {
                userContentParts.Add(filePart);
            }
        }

        // Add skipped files note to text part
        if (skippedFiles.Count > 0)
        {
            textBuilder.AppendLine();
            textBuilder.AppendLine("The following files could not be read and must be noted in the feedback:");
            foreach (var skipped in skippedFiles)
            {
                textBuilder.AppendLine($"- {skipped}");
            }
        }

        // Add the text part at the beginning
        userContentParts.Insert(0, new { type = "text", text = textBuilder.ToString() });

        // Build the request body
        var requestBody = new
        {
            model = model,
            temperature = 0,
            stream = false,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = GetSystemPrompt(request.MaxGrade) },
                new { role = "user", content = userContentParts }
            },
            plugins = !string.IsNullOrWhiteSpace(pdfEngine) ? new object[]
            {
                new { id = "file-parser", pdf = new { engine = pdfEngine } }
            } : null
        };

        var jsonOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        var json = JsonSerializer.Serialize(requestBody, jsonOptions);
        var url = $"{baseUrl.TrimEnd('/')}/chat/completions";

        var attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var requestMessage = new HttpRequestMessage(HttpMethod.Post, url);
            requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            if (!string.IsNullOrWhiteSpace(appName))
            {
                requestMessage.Headers.TryAddWithoutValidation("X-Title", appName);
            }
            requestMessage.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(requestTimeoutSeconds));

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(requestMessage, linkedCts.Token);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw new InvalidOperationException("Request timed out.");
            }

            // Check quota header
            if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var quotaValues))
            {
                if (int.TryParse(quotaValues.FirstOrDefault(), out var quotaRemaining) && quotaRemaining <= 0)
                {
                    throw new clsAiQuotaExceededException("AI provider rate limit or daily quota reached.");
                }
            }

            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
                return ParseGraderResponse(responseJson);
            }

            // Handle retryable status codes
            var statusCode = (int)response.StatusCode;
            if (statusCode == 429 || statusCode == 503)
            {
                if (attempt < maxRetries)
                {
                    var delay = CalculateRetryDelay(response, attempt);
                    if (delay > TimeSpan.FromSeconds(30))
                    {
                        delay = TimeSpan.FromSeconds(30);
                    }

                    if (delay.TotalSeconds > requestTimeoutSeconds)
                    {
                        throw new clsAiQuotaExceededException("AI provider rate limit or daily quota reached.");
                    }

                    attempt++;
                    await Task.Delay(delay, cancellationToken);
                    continue;
                }
                else
                {
                    // Retries exhausted for 429/503
                    throw new clsAiQuotaExceededException("AI provider rate limit or daily quota reached.");
                }
            }

            // Non-retryable error
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var truncatedError = errorBody.Length > 500 ? errorBody[..500] : errorBody;
            throw new InvalidOperationException($"AI provider returned error {(int)response.StatusCode}: {truncatedError}");
        }
    }

    private static string GetSystemPrompt(decimal maxGrade)
    {
        return $@"You are an academic grader. Return ONLY a JSON object with exactly two fields:
- ""grade"": a number between 0 and {maxGrade.ToString(CultureInfo.InvariantCulture)} (inclusive)
- ""feedback"": a string of at most 2000 characters

Be fair and base the grade only on the provided answer key/instructions and the student submission.
Reply in the language of the assignment.
If you are told that some files could not be read, mention this in your feedback.";
    }

    private object? CreateFilePart(GraderFile file, List<string> skippedFiles)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var mime = file.MimeType?.ToLowerInvariant() ?? "";

        // PDF
        if (ext == ".pdf" || mime.Contains("pdf"))
        {
            var base64 = Convert.ToBase64String(file.Content);
            return new
            {
                type = "file",
                file = new
                {
                    filename = file.FileName,
                    file_data = $"data:application/pdf;base64,{base64}"
                }
            };
        }

        // Images
        var imageExtensions = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp" };
        if (imageExtensions.Contains(ext) || mime.StartsWith("image/"))
        {
            var actualMime = mime;
            if (string.IsNullOrWhiteSpace(actualMime))
            {
                actualMime = ext switch
                {
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".gif" => "image/gif",
                    ".webp" => "image/webp",
                    ".bmp" => "image/bmp",
                    _ => "application/octet-stream"
                };
            }
            var base64 = Convert.ToBase64String(file.Content);
            return new
            {
                type = "image_url",
                image_url = new
                {
                    url = $"data:{actualMime};base64,{base64}"
                }
            };
        }

        // Text-based files
        var textExtensions = new[] { ".txt", ".md", ".csv", ".json", ".xml", ".html", ".htm", ".cs", ".java", ".py", ".js", ".ts", ".sql", ".log" };
        if (textExtensions.Contains(ext) || mime.StartsWith("text/"))
        {
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
            var content = encoding.GetString(file.Content);
            return new
            {
                type = "text",
                text = $"{file.FileName}:\n{content}"
            };
        }

        // Office/ZIP and anything else - skip
        skippedFiles.Add(file.FileName);
        return null;
    }

    private TimeSpan CalculateRetryDelay(HttpResponseMessage response, int attempt)
    {
        // Try Retry-After header first
        if (response.Headers.TryGetValues("Retry-After", out var retryAfterValues))
        {
            var retryAfter = retryAfterValues.FirstOrDefault();
            if (!string.IsNullOrEmpty(retryAfter))
            {
                // Try parsing as seconds
                if (int.TryParse(retryAfter, out var seconds))
                {
                    return TimeSpan.FromSeconds(seconds);
                }
                // Try parsing as HTTP date
                if (DateTimeOffset.TryParse(retryAfter, out var date))
                {
                    var delay = date - DateTimeOffset.UtcNow;
                    return delay > TimeSpan.Zero ? delay : TimeSpan.FromSeconds(1);
                }
            }
        }

        // Try X-RateLimit-Reset header (interpret as seconds from now if small, else as unix timestamp)
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var resetValues))
        {
            var resetValue = resetValues.FirstOrDefault();
            if (!string.IsNullOrEmpty(resetValue) && long.TryParse(resetValue, out var reset))
            {
                // If it's a small number (< 10000), treat as seconds from now
                if (reset < 10000)
                {
                    return TimeSpan.FromSeconds(reset);
                }
                // Otherwise treat as unix timestamp (seconds or milliseconds)
                var resetDate = reset > 1000000000000
                    ? DateTimeOffset.FromUnixTimeMilliseconds(reset)
                    : DateTimeOffset.FromUnixTimeSeconds(reset);
                var delay = resetDate - DateTimeOffset.UtcNow;
                return delay > TimeSpan.Zero ? delay : TimeSpan.FromSeconds(1);
            }
        }

        // Exponential backoff: 2^attempt seconds
        return TimeSpan.FromSeconds(Math.Pow(2, attempt));
    }

    private GraderGradeResult ParseGraderResponse(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        string? content = null;

        if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
        {
            var firstChoice = choices[0];
            if (firstChoice.TryGetProperty("message", out var message))
            {
                if (message.TryGetProperty("content", out var contentElement))
                {
                    if (contentElement.ValueKind == JsonValueKind.String)
                    {
                        content = contentElement.GetString();
                    }
                    else if (contentElement.ValueKind == JsonValueKind.Array)
                    {
                        // Handle array of parts (some models return content as array)
                        var parts = new List<string>();
                        foreach (var part in contentElement.EnumerateArray())
                        {
                            if (part.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
                            {
                                parts.Add(textElement.GetString()!);
                            }
                        }
                        content = string.Join("", parts);
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("AI provider returned an unreadable grading response.");
        }

        // Handle fenced JSON blocks (```json ... ```)
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```"))
        {
            var lines = trimmed.Split('\n');
            if (lines.Length >= 3)
            {
                // Remove first line (```json or ```) and last line (```)
                trimmed = string.Join("\n", lines.Skip(1).Take(lines.Length - 2)).Trim();
            }
        }

        var deserializeOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };

        var result = JsonSerializer.Deserialize<GraderGradeResult>(trimmed, deserializeOptions);
        if (result is null)
        {
            throw new InvalidOperationException("AI provider returned an unreadable grading response.");
        }

        return result;
    }
}