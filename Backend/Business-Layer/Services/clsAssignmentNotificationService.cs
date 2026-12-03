using System.Globalization;
using System.Net;
using Business_Layer.Interfaces;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;

namespace Business_Layer.Services;

public class clsAssignmentNotificationService : IAssignmentNotificationService
{
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IEmailSender _emailSender;

    public clsAssignmentNotificationService(
        IAssignmentRepository assignmentRepository,
        IEmailSender emailSender)
    {
        _assignmentRepository = assignmentRepository;
        _emailSender = emailSender;
    }

    public async Task SendNewAssignmentEmailsAsync(
        long assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0)
        {
            return;
        }

        var assignment = await _assignmentRepository.GetNotificationInfoAsync(assignmentId);
        if (assignment is null)
        {
            return;
        }

        var emails = await _assignmentRepository.GetConfirmedAcceptedStudentEmailsAsync(
            assignment.EnrolledSubjectId);
        if (emails.Count == 0)
        {
            return;
        }

        var subject = $"New assignment: {assignment.Name} - {assignment.SubjectName}";
        var body = BuildBody(assignment);

        await _emailSender.SendBccAsync(emails, subject, body, cancellationToken);
    }

    public async Task SendSubmissionGradedEmailAsync(
        long submissionId,
        CancellationToken cancellationToken = default)
    {
        if (submissionId <= 0)
        {
            return;
        }

        var submission = await _assignmentRepository.GetSubmissionGradedNotificationAsync(submissionId);
        if (submission is null || string.IsNullOrWhiteSpace(submission.StudentEmail))
        {
            return;
        }

        var subject = $"Submission graded: {submission.AssignmentName} - {submission.SubjectName}";
        var body = BuildGradedBody(submission);

        await _emailSender.SendAsync(submission.StudentEmail, subject, body, cancellationToken);
    }

    private static string BuildGradedBody(SubmissionGradedNotificationDTO submission)
    {
        var name = string.IsNullOrWhiteSpace(submission.StudentName)
            ? "there"
            : Encode(submission.StudentName);
        var feedback = string.IsNullOrWhiteSpace(submission.Feedback)
            ? "No feedback"
            : Encode(submission.Feedback);

        return $"<p>Hi {name},</p>" +
               "<p>Your submission was graded.</p>" +
               "<ul>" +
               $"<li><strong>Subject:</strong> {Encode(submission.SubjectName)}</li>" +
               $"<li><strong>Assignment:</strong> {Encode(submission.AssignmentName)}</li>" +
               $"<li><strong>Grade:</strong> {submission.Grade.ToString(CultureInfo.InvariantCulture)} / " +
               $"{submission.MaxGrade.ToString(CultureInfo.InvariantCulture)}</li>" +
               $"<li><strong>Feedback:</strong> {feedback}</li>" +
               "</ul>";
    }

    private static string BuildBody(AssignmentNotificationDTO assignment)
    {
        var description = string.IsNullOrWhiteSpace(assignment.Description)
            ? "No description"
            : Encode(assignment.Description);
        var deadline = assignment.DeadlineUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

        return $"<p>A new assignment was posted in <strong>{Encode(assignment.SubjectName)}</strong>.</p>" +
               "<ul>" +
               $"<li><strong>Name:</strong> {Encode(assignment.Name)}</li>" +
               $"<li><strong>Description:</strong> {description}</li>" +
               $"<li><strong>Submission type:</strong> {assignment.SubmissionType}</li>" +
               $"<li><strong>Max grade:</strong> {assignment.MaxGrade.ToString(CultureInfo.InvariantCulture)}</li>" +
               $"<li><strong>Deadline (UTC):</strong> {deadline}</li>" +
               "</ul>";
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
