using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;

namespace Business_Layer.Services;

public class clsEnrollmentNotificationService : IEnrollmentNotificationService
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly IEmailSender _emailSender;

    public clsEnrollmentNotificationService(
        ISubjectRepository subjectRepository,
        IEmailSender emailSender)
    {
        _subjectRepository = subjectRepository;
        _emailSender = emailSender;
    }

    public async Task SendAcceptanceEmailsAsync(
        IReadOnlyList<long> enrollmentIds,
        CancellationToken cancellationToken = default)
    {
        if (enrollmentIds is null || enrollmentIds.Count == 0)
        {
            return;
        }

        var notifications = await _subjectRepository.GetAcceptanceNotificationInfoAsync(enrollmentIds);
        if (notifications is null || notifications.Count == 0)
        {
            return;
        }

        var emails = notifications
            .Where(n => !string.IsNullOrWhiteSpace(n.StudentEmail))
            .Select(n => n.StudentEmail!.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (emails.Count == 0)
        {
            return;
        }

        var subjectNames = notifications
            .Where(n => !string.IsNullOrWhiteSpace(n.SubjectName))
            .Select(n => n.SubjectName!)
            .Distinct()
            .OrderBy(n => n)
            .ToList();

        var subject = "Enrollment accepted";
        var body = BuildBody(subjectNames);

        await _emailSender.SendBccAsync(emails, subject, body, cancellationToken);
    }

    private static string BuildBody(IReadOnlyList<string> subjectNames)
    {
        var subjectListHtml = string.Join(
            string.Empty,
            subjectNames.Select(n => $"<li>{WebUtility.HtmlEncode(n)}</li>"));

        return $"<p>You have been accepted into the following subject(s):</p>" +
               $"<ul>{subjectListHtml}</ul>";
    }
}