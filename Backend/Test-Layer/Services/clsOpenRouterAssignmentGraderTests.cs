using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Test_Layer.Services;

public class clsOpenRouterAssignmentGraderTests
{
    private readonly clsAiGradingSettings _settings;

    public clsOpenRouterAssignmentGraderTests()
    {
        _settings = new clsAiGradingSettings
        {
            ApiKey = "test-key",
            BaseUrl = "https://openrouter.ai/api/v1",
            Model = "meta/muse-ember-1.1:free",
            MaxRetries = 3,
            RequestTimeoutSeconds = 30,
            MaxInputBytesPerSubmission = 10485760,
            AppName = "test",
            Provider = "OpenRouter"
        };
    }

    [Fact]
    public async Task GradeAsync_SendsPdfAsFilePart()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 15.5, \"feedback\": \"Good work\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            AnswerFile = new GraderFile { FileName = "answer.pdf", MimeType = "application/pdf", Content = new byte[] { 1, 2, 3 } },
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "submission.pdf", MimeType = "application/pdf", Content = new byte[] { 4, 5, 6 } }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(15.5m, result.Grade);
        Assert.Equal("Good work", result.Feedback);

        var requestBody = JsonDocument.Parse(handler.LastRequestBody!).RootElement;
        var messages = requestBody.GetProperty("messages");
        var userMessage = messages[1];
        var content = userMessage.GetProperty("content");

        // Check that PDF files are sent as file parts
        var hasPdfFilePart = false;
        foreach (var part in content.EnumerateArray())
        {
            if (part.TryGetProperty("type", out var type) && type.GetString() == "file")
            {
                hasPdfFilePart = true;
                Assert.StartsWith("data:application/pdf;base64,", part.GetProperty("file").GetProperty("file_data").GetString());
            }
        }
        Assert.True(hasPdfFilePart);
    }

    [Fact]
    public async Task GradeAsync_SendsImageAsImageUrlPart()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 18.0, \"feedback\": \"Excellent\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "diagram.png", MimeType = "image/png", Content = new byte[] { 1, 2, 3 } }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(18.0m, result.Grade);

        var requestBody = JsonDocument.Parse(handler.LastRequestBody!).RootElement;
        var messages = requestBody.GetProperty("messages");
        var userMessage = messages[1];
        var content = userMessage.GetProperty("content");

        var hasImageUrlPart = false;
        foreach (var part in content.EnumerateArray())
        {
            if (part.TryGetProperty("type", out var type) && type.GetString() == "image_url")
            {
                hasImageUrlPart = true;
                Assert.StartsWith("data:image/png;base64,", part.GetProperty("image_url").GetProperty("url").GetString());
            }
        }
        Assert.True(hasImageUrlPart);
    }

    [Fact]
    public async Task GradeAsync_SendsTextFileAsInlineText()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 12.0, \"feedback\": \"Okay\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "code.cs", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("public class Test {}") }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(12.0m, result.Grade);

        var requestBody = JsonDocument.Parse(handler.LastRequestBody!).RootElement;
        var messages = requestBody.GetProperty("messages");
        var userMessage = messages[1];
        var content = userMessage.GetProperty("content");

        var hasTextPart = false;
        foreach (var part in content.EnumerateArray())
        {
            if (part.TryGetProperty("type", out var type) && type.GetString() == "text")
            {
                var text = part.GetProperty("text").GetString();
                if (text != null && text.Contains("code.cs:") && text.Contains("public class Test {}"))
                {
                    hasTextPart = true;
                }
            }
        }
        Assert.True(hasTextPart);
    }

    [Fact]
    public async Task GradeAsync_SkipsDocxAndZipFiles()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 10.0, \"feedback\": \"Some files could not be read\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "document.docx", MimeType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document", Content = new byte[] { 1, 2, 3 } },
                new GraderFile { FileName = "archive.zip", MimeType = "application/zip", Content = new byte[] { 4, 5, 6 } }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(10.0m, result.Grade);

        var requestBody = JsonDocument.Parse(handler.LastRequestBody!).RootElement;
        var messages = requestBody.GetProperty("messages");
        var userMessage = messages[1];
        var content = userMessage.GetProperty("content");

        // Check that docx and zip are NOT in the content parts (no file_data or image_url for them)
        var textParts = new List<string>();
        foreach (var part in content.EnumerateArray())
        {
            if (part.TryGetProperty("type", out var type) && type.GetString() == "text")
            {
                textParts.Add(part.GetProperty("text").GetString()!);
            }
        }

        var fullText = string.Join("\n", textParts);
        Assert.Contains("document.docx", fullText);
        Assert.Contains("archive.zip", fullText);
        Assert.Contains("could not be read", fullText);
    }

    [Fact]
    public async Task GradeAsync_ParsesFencedJsonResponse()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "```json\n{\"grade\": 12.5, \"feedback\": \"ok\"}\n```" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "test.txt", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("test") }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(12.5m, result.Grade);
        Assert.Equal("ok", result.Feedback);
    }

    [Fact]
    public async Task GradeAsync_RetriesOn429ThenSucceeds()
    {
        var handler = new FakeHttpMessageHandler();
        // First response: 429 with Retry-After: 0
        handler.SetResponse(new HttpResponseMessage((HttpStatusCode)429)
        {
            Headers =
            {
                { "Retry-After", "0" }
            },
            Content = new StringContent("Rate limited", Encoding.UTF8, "text/plain")
        });
        // Second response: success
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 14.0, \"feedback\": \"Retry worked\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "test.txt", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("test") }
            }
        };

        var result = await grader.GradeAsync(request);

        Assert.Equal(14.0m, result.Grade);
        Assert.Equal("Retry worked", result.Feedback);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GradeAsync_ThrowsQuotaException_WhenPersistent429()
    {
        var settings = new clsAiGradingSettings
        {
            ApiKey = "test-key",
            BaseUrl = "https://openrouter.ai/api/v1",
            Model = "meta/muse-ember-1.1:free",
            MaxRetries = 2,
            RequestTimeoutSeconds = 30,
            MaxInputBytesPerSubmission = 10485760,
            AppName = "test"
        };

        var handler = new FakeHttpMessageHandler();
        // All responses: 429 with Retry-After: 0
        for (int i = 0; i < 3; i++) // MaxRetries + 1 attempts
        {
            handler.SetResponse(new HttpResponseMessage((HttpStatusCode)429)
            {
                Headers =
                {
                    { "Retry-After", "0" }
                },
                Content = new StringContent("Rate limited", Encoding.UTF8, "text/plain")
            });
        }

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "test.txt", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("test") }
            }
        };

        var exception = await Assert.ThrowsAsync<clsAiQuotaExceededException>(() => grader.GradeAsync(request));
        Assert.Contains("quota", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GradeAsync_ThrowsQuotaException_WhenXRateLimitRemainingZero()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Headers =
            {
                { "X-RateLimit-Remaining", "0" }
            },
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { content = "{\"grade\": 15.0, \"feedback\": \"ok\"}" } }
                }
            }), Encoding.UTF8, "application/json")
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(_settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(_settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "test.txt", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("test") }
            }
        };

        var exception = await Assert.ThrowsAsync<clsAiQuotaExceededException>(() => grader.GradeAsync(request));
        Assert.Contains("quota", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GradeAsync_ThrowsInvalidOperationException_WhenApiKeyEmpty()
    {
        var settings = new clsAiGradingSettings
        {
            ApiKey = "",
            BaseUrl = "https://openrouter.ai/api/v1",
            Model = "meta/muse-ember-1.1:free",
            MaxRetries = 3,
            RequestTimeoutSeconds = 30,
            MaxInputBytesPerSubmission = 10485760,
            AppName = "test"
        };

        var httpClient = new HttpClient(new FakeHttpMessageHandler()) { BaseAddress = new Uri(settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "test.txt", MimeType = "text/plain", Content = Encoding.UTF8.GetBytes("test") }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => grader.GradeAsync(request));
        Assert.Contains("ApiKey is not configured", exception.Message);
    }

    [Fact]
    public async Task GradeAsync_ThrowsInvalidOperationException_WhenExceedsMaxInputBytes()
    {
        var settings = new clsAiGradingSettings
        {
            ApiKey = "test-key",
            BaseUrl = "https://openrouter.ai/api/v1",
            Model = "meta/muse-ember-1.1:free",
            MaxRetries = 3,
            RequestTimeoutSeconds = 30,
            MaxInputBytesPerSubmission = 100, // Very small limit
            AppName = "test"
        };

        var httpClient = new HttpClient(new FakeHttpMessageHandler()) { BaseAddress = new Uri(settings.BaseUrl) };
        var grader = new clsOpenRouterAssignmentGrader(httpClient, Options.Create(settings));

        var request = new GraderGradeRequest
        {
            AssignmentName = "Test Assignment",
            MaxGrade = 20,
            StudentName = "Test Student",
            Files = new List<GraderFile>
            {
                new GraderFile { FileName = "large.txt", MimeType = "text/plain", Content = new byte[200] }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => grader.GradeAsync(request));
        Assert.Contains("maximum allowed size", exception.Message);
    }

    private class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new();
        public string? LastRequestBody { get; private set; }
        public int RequestCount { get; private set; }

        public void SetResponse(HttpResponseMessage response)
        {
            _responses.Enqueue(response);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            if (request.Content != null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            if (_responses.Count > 0)
            {
                return _responses.Dequeue();
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    choices = new[]
                    {
                        new { message = new { content = "{\"grade\": 10.0, \"feedback\": \"default\"}" } }
                    }
                }), Encoding.UTF8, "application/json")
            };
        }
    }
}