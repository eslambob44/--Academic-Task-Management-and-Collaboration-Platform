using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Business_Layer.Interfaces;

public interface IAiService
{
    Task<string> StartSessionAsync(string modelName, string? systemInstruction = null, CancellationToken cancellationToken = default);
    Task<string> SendMessageAsync(string sessionId, string text, IEnumerable<(Stream Content, string MimeType, string? FileName)>? files = null, CancellationToken cancellationToken = default);
    Task<string> SendMessageUntilSuccessAsync(string sessionId, string text, IEnumerable<(Stream Content, string MimeType, string? FileName)>? files = null, CancellationToken cancellationToken = default);
    Task EndSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<string> UploadFileAsync(Stream content, string mimeType, string? fileName = null, CancellationToken cancellationToken = default);
}