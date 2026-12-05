using System.Net;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;
using Microsoft.Extensions.Options;
using DriveFile = Google.Apis.Drive.v3.Data.File;
using GoogleTokenResponse = Google.Apis.Auth.OAuth2.Responses.TokenResponse;

namespace Business_Layer.Services;

public class clsGoogleDriveService : IDriveService
{
    private readonly clsGoogleDriveSettings _settings;
    private readonly Lazy<DriveService> _driveService;

    public clsGoogleDriveService(IOptions<clsGoogleDriveSettings> settings)
    {
        _settings = settings.Value;

        ValidateSetting(_settings.ClientId, "GoogleDrive:ClientId");
        ValidateSetting(_settings.ClientSecret, "GoogleDrive:ClientSecret");
        ValidateSetting(_settings.RefreshToken, "GoogleDrive:RefreshToken");

        _driveService = new Lazy<DriveService>(CreateDriveService);
    }

    public async Task<DriveUploadResult> UploadAsync(
        IEnumerable<DriveUploadFile> files,
        string folderName,
        CancellationToken cancellationToken = default)
    {
        if (files is null)
            throw new ArgumentNullException(nameof(files));

        if (string.IsNullOrWhiteSpace(folderName))
            throw new ArgumentException("Folder name must not be empty.", nameof(folderName));

        var uploadFiles = files.ToList();
        if (uploadFiles.Count == 0)
            throw new ArgumentException("At least one file is required.", nameof(files));

        var drive = _driveService.Value;

        var folderMetadata = new DriveFile
        {
            Name = folderName,
            MimeType = "application/vnd.google-apps.folder"
        };

        if (!string.IsNullOrWhiteSpace(_settings.RootFolderId))
            folderMetadata.Parents = new[] { _settings.RootFolderId };

        var folderRequest = drive.Files.Create(folderMetadata);
        folderRequest.Fields = "id";
        var folder = await folderRequest.ExecuteAsync(cancellationToken);

        var metadataList = new List<DriveFileMetadata>(uploadFiles.Count);

        foreach (var file in uploadFiles)
        {
            var mimeType = string.IsNullOrWhiteSpace(file.MimeType)
                ? "application/octet-stream"
                : file.MimeType;

            var fileMetadata = new DriveFile
            {
                Name = file.FileName,
                MimeType = mimeType,
                Parents = new[] { folder.Id }
            };

            var uploadRequest = drive.Files.Create(fileMetadata, file.Content, mimeType);
            uploadRequest.Fields = "id, name, mimeType, size, webViewLink, createdTime";
            var progress = await uploadRequest.UploadAsync(cancellationToken);
            progress.ThrowOnFailure();
            var result = uploadRequest.ResponseBody;

            metadataList.Add(new DriveFileMetadata
            {
                DriveFileId = result.Id,
                FileName = result.Name,
                MimeType = result.MimeType,
                SizeInBytes = ResolveSize(result.Size, file.Content),
                WebViewLink = result.WebViewLink,
                UploadedAtUtc = (result.CreatedTimeDateTimeOffset ?? DateTimeOffset.UtcNow).UtcDateTime
            });
        }

        return new DriveUploadResult
        {
            FolderId = folder.Id,
            Files = metadataList
        };
    }

    public async Task<DriveUploadResult> UploadToFolderAsync(
        IEnumerable<DriveUploadFile> files,
        string folderId,
        CancellationToken cancellationToken = default)
    {
        if (files is null)
            throw new ArgumentNullException(nameof(files));

        if (string.IsNullOrWhiteSpace(folderId))
            throw new ArgumentException("Folder id must not be empty.", nameof(folderId));

        var uploadFiles = files.ToList();
        if (uploadFiles.Count == 0)
            throw new ArgumentException("At least one file is required.", nameof(files));

        var drive = _driveService.Value;

        var metadataList = new List<DriveFileMetadata>(uploadFiles.Count);

        foreach (var file in uploadFiles)
        {
            var mimeType = string.IsNullOrWhiteSpace(file.MimeType)
                ? "application/octet-stream"
                : file.MimeType;

            var fileMetadata = new DriveFile
            {
                Name = file.FileName,
                MimeType = mimeType,
                Parents = new[] { folderId }
            };

            var uploadRequest = drive.Files.Create(fileMetadata, file.Content, mimeType);
            uploadRequest.Fields = "id, name, mimeType, size, webViewLink, createdTime";
            var progress = await uploadRequest.UploadAsync(cancellationToken);
            progress.ThrowOnFailure();
            var result = uploadRequest.ResponseBody;

            metadataList.Add(new DriveFileMetadata
            {
                DriveFileId = result.Id,
                FileName = result.Name,
                MimeType = result.MimeType,
                SizeInBytes = ResolveSize(result.Size, file.Content),
                WebViewLink = result.WebViewLink,
                UploadedAtUtc = (result.CreatedTimeDateTimeOffset ?? DateTimeOffset.UtcNow).UtcDateTime
            });
        }

        return new DriveUploadResult
        {
            FolderId = folderId,
            Files = metadataList
        };
    }

    public async Task<DriveDownloadResult?> DownloadAsync(
        string driveFileId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(driveFileId))
            throw new ArgumentException("Drive file id must not be empty.", nameof(driveFileId));

        var drive = _driveService.Value;

        var getRequest = drive.Files.Get(driveFileId);
        getRequest.Fields = "id, name, mimeType, size";

        DriveFile metadata;
        try
        {
            metadata = await getRequest.ExecuteAsync(cancellationToken);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        using var destination = new MemoryStream();
        var downloadRequest = drive.Files.Get(driveFileId);
        await downloadRequest.DownloadAsync(destination, cancellationToken);

        return new DriveDownloadResult
        {
            Content = destination.ToArray(),
            FileName = metadata.Name,
            MimeType = metadata.MimeType
        };
    }

    public async Task<bool> DeleteAsync(
        string driveFileId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(driveFileId))
            throw new ArgumentException("Drive file id must not be empty.", nameof(driveFileId));

        var drive = _driveService.Value;

        try
        {
            await drive.Files.Delete(driveFileId).ExecuteAsync(cancellationToken);
            return true;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<DriveFileMetadata>> ListFilesInFolderAsync(
        string folderId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderId))
            throw new ArgumentException("Folder id must not be empty.", nameof(folderId));

        var drive = _driveService.Value;
        var result = new List<DriveFileMetadata>();
        string? pageToken = null;

        do
        {
            var listRequest = drive.Files.List();
            listRequest.Q = $"'{folderId}' in parents and trashed = false";
            listRequest.Fields = "nextPageToken, files(id, name, mimeType, size, webViewLink, createdTime)";
            listRequest.PageToken = pageToken;

            var response = await listRequest.ExecuteAsync(cancellationToken);

            if (response.Files is not null)
            {
                foreach (var file in response.Files)
                {
                    result.Add(new DriveFileMetadata
                    {
                        DriveFileId = file.Id,
                        FileName = file.Name,
                        MimeType = file.MimeType,
                        SizeInBytes = file.Size ?? 0,
                        WebViewLink = file.WebViewLink,
                        UploadedAtUtc = (file.CreatedTimeDateTimeOffset ?? DateTimeOffset.UtcNow).UtcDateTime
                    });
                }
            }

            pageToken = response.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));

        return result;
    }

    public async Task<string> EnsureFolderPathAsync(
        IReadOnlyList<string> folderPath,
        CancellationToken cancellationToken = default)
    {
        if (folderPath is null)
            throw new ArgumentNullException(nameof(folderPath));

        if (string.IsNullOrWhiteSpace(_settings.RootFolderId))
            throw new InvalidOperationException("Missing required Google Drive setting: GoogleDrive:RootFolderId.");

        if (folderPath.Count == 0)
            return _settings.RootFolderId;

        var drive = _driveService.Value;
        var parentId = _settings.RootFolderId;

        foreach (var segment in folderPath)
        {
            if (string.IsNullOrWhiteSpace(segment))
                throw new ArgumentException("Folder path segments must not be empty.", nameof(folderPath));

            var listRequest = drive.Files.List();
            listRequest.Q = $"'{parentId}' in parents and mimeType = 'application/vnd.google-apps.folder' and trashed = false and name = '{EscapeQueryValue(segment)}'";
            listRequest.Fields = "files(id, name)";

            var response = await listRequest.ExecuteAsync(cancellationToken);
            var existingId = response.Files?.FirstOrDefault()?.Id;

            if (!string.IsNullOrWhiteSpace(existingId))
            {
                parentId = existingId;
                continue;
            }

            var folderMetadata = new DriveFile
            {
                Name = segment,
                MimeType = "application/vnd.google-apps.folder",
                Parents = new[] { parentId }
            };

            var createRequest = drive.Files.Create(folderMetadata);
            createRequest.Fields = "id";
            var created = await createRequest.ExecuteAsync(cancellationToken);
            parentId = created.Id!;
        }

        return parentId;
    }

    public async Task<bool> RenameAsync(
        string driveFileId,
        string newName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(driveFileId))
            throw new ArgumentException("Drive file id must not be empty.", nameof(driveFileId));

        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("New name must not be empty.", nameof(newName));

        var drive = _driveService.Value;

        try
        {
            var updateRequest = drive.Files.Update(new DriveFile { Name = newName }, driveFileId);
            updateRequest.Fields = "id";
            await updateRequest.ExecuteAsync(cancellationToken);
            return true;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<bool> MoveFolderAsync(
        string folderId,
        string newParentId,
        string newName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderId))
            throw new ArgumentException("Folder id must not be empty.", nameof(folderId));

        if (string.IsNullOrWhiteSpace(newParentId))
            throw new ArgumentException("New parent id must not be empty.", nameof(newParentId));

        var drive = _driveService.Value;

        try
        {
            var updateRequest = drive.Files.Update(new DriveFile
            {
                Name = newName,
                Parents = new[] { newParentId }
            }, folderId);
            updateRequest.Fields = "id, parents";
            updateRequest.RemoveParents = await GetParentIdAsync(drive, folderId, cancellationToken);
            await updateRequest.ExecuteAsync(cancellationToken);
            return true;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task<string> GetParentIdAsync(DriveService drive, string folderId, CancellationToken cancellationToken)
    {
        try
        {
            var getRequest = drive.Files.Get(folderId);
            getRequest.Fields = "parents";
            var file = await getRequest.ExecuteAsync(cancellationToken);
            return file.Parents?.FirstOrDefault() ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private DriveService CreateDriveService()
    {
        var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets
            {
                ClientId = _settings.ClientId,
                ClientSecret = _settings.ClientSecret
            },
            Scopes = new[] { DriveService.Scope.Drive }
        });

        var tokenResponse = new GoogleTokenResponse
        {
            RefreshToken = _settings.RefreshToken
        };

        var credential = new UserCredential(flow, "user", tokenResponse);

        return new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = _settings.ApplicationName
        });
    }

    private static void ValidateSetting(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Missing required Google Drive setting: {name}.");
    }

    private static string EscapeQueryValue(string value) =>
        value.Replace("\\", "\\\\").Replace("'", "\\'");

    private static long ResolveSize(long? reportedSize, Stream content)
    {
        if (reportedSize.HasValue)
            return reportedSize.Value;

        if (content.CanSeek)
            return Math.Max(0, content.Length - content.Position);

        return 0;
    }
}
