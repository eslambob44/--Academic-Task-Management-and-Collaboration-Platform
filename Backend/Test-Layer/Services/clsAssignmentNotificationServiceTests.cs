using Business_Layer.Interfaces;
using Business_Layer.Services;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsAssignmentNotificationServiceTests
{
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IEmailSender _emailSender;
    private readonly clsAssignmentNotificationService _service;

    public clsAssignmentNotificationServiceTests()
    {
        _assignmentRepository = Substitute.For<IAssignmentRepository>();
        _emailSender = Substitute.For<IEmailSender>();

        _assignmentRepository.GetNotificationInfoAsync(10)
            .Returns(Task.FromResult<AssignmentNotificationDTO?>(NewInfo()));
        _assignmentRepository.GetConfirmedAcceptedStudentEmailsAsync(4)
            .Returns(Task.FromResult<IReadOnlyList<string>>(new[] { "a@example.com", "b@example.com" }));

        _service = new clsAssignmentNotificationService(_assignmentRepository, _emailSender);
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_DoesNothing_WhenAssignmentIdIsInvalid()
    {
        await _service.SendNewAssignmentEmailsAsync(0);

        await _assignmentRepository.DidNotReceive()
            .GetNotificationInfoAsync(Arg.Any<long>());
        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_DoesNothing_WhenAssignmentIsMissing()
    {
        _assignmentRepository.GetNotificationInfoAsync(10)
            .Returns(Task.FromResult<AssignmentNotificationDTO?>(null));

        await _service.SendNewAssignmentEmailsAsync(10);

        await _assignmentRepository.DidNotReceive()
            .GetConfirmedAcceptedStudentEmailsAsync(Arg.Any<long>());
        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_DoesNothing_WhenThereAreNoRecipients()
    {
        _assignmentRepository.GetConfirmedAcceptedStudentEmailsAsync(4)
            .Returns(Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>()));

        await _service.SendNewAssignmentEmailsAsync(10);

        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_SendsOneBccEmail_WithAllRecipientsAndInfo()
    {
        await _service.SendNewAssignmentEmailsAsync(10);

        var call = Assert.Single(_emailSender.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(IEmailSender.SendBccAsync));
        var args = call.GetArguments();
        var recipients = Assert.IsAssignableFrom<IReadOnlyList<string>>(args[0]);
        var subject = Assert.IsType<string>(args[1]);
        var body = Assert.IsType<string>(args[2]);

        Assert.Equal(new[] { "a@example.com", "b@example.com" }, recipients);
        Assert.Contains("Chapter 3 exercise", subject, StringComparison.Ordinal);
        Assert.Contains("Embedded Systems", subject, StringComparison.Ordinal);
        Assert.Contains("Solve problems", body, StringComparison.Ordinal);
        Assert.Contains("Submission type:</strong> File", body, StringComparison.Ordinal);
        Assert.Contains("Max grade:</strong> 20", body, StringComparison.Ordinal);
        Assert.Contains("Deadline (UTC):</strong> 2026-12-20 22:00 UTC", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_HtmlEncodesDescription()
    {
        var info = NewInfo();
        info.Description = "<script>alert('x')</script>";
        _assignmentRepository.GetNotificationInfoAsync(10)
            .Returns(Task.FromResult<AssignmentNotificationDTO?>(info));

        await _service.SendNewAssignmentEmailsAsync(10);

        var call = Assert.Single(_emailSender.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(IEmailSender.SendBccAsync));
        var body = Assert.IsType<string>(call.GetArguments()[2]);
        Assert.Contains("&lt;script&gt;", body, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendNewAssignmentEmailsAsync_PropagatesSendFailure()
    {
        _emailSender.SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("SMTP is down")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SendNewAssignmentEmailsAsync(10));
    }

    [Fact]
    public async Task SendSubmissionGradedEmailAsync_DoesNothing_WhenSubmissionIdIsInvalid()
    {
        await _service.SendSubmissionGradedEmailAsync(0);

        await _assignmentRepository.DidNotReceive()
            .GetSubmissionGradedNotificationAsync(Arg.Any<long>());
        await _emailSender.DidNotReceive()
            .SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendSubmissionGradedEmailAsync_DoesNothing_WhenInfoIsMissing()
    {
        _assignmentRepository.GetSubmissionGradedNotificationAsync(501)
            .Returns(Task.FromResult<SubmissionGradedNotificationDTO?>(null));

        await _service.SendSubmissionGradedEmailAsync(501);

        await _emailSender.DidNotReceive()
            .SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendSubmissionGradedEmailAsync_SendsEmail_WithGradeAndFeedback()
    {
        _assignmentRepository.GetSubmissionGradedNotificationAsync(501)
            .Returns(Task.FromResult<SubmissionGradedNotificationDTO?>(NewGradedInfo()));

        await _service.SendSubmissionGradedEmailAsync(501);

        var call = Assert.Single(_emailSender.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(IEmailSender.SendAsync));
        var args = call.GetArguments();
        var subject = Assert.IsType<string>(args[1]);
        var body = Assert.IsType<string>(args[2]);

        Assert.Equal("student@example.com", args[0]);
        Assert.Contains("Chapter 3 exercise", subject, StringComparison.Ordinal);
        Assert.Contains("Embedded Systems", subject, StringComparison.Ordinal);
        Assert.Contains("Grade:</strong> 18.5 / 20", body, StringComparison.Ordinal);
        Assert.Contains("Good work, fix question 4.", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendSubmissionGradedEmailAsync_UsesNoFeedbackPlaceholder()
    {
        var info = NewGradedInfo();
        info.Feedback = null;
        _assignmentRepository.GetSubmissionGradedNotificationAsync(501)
            .Returns(Task.FromResult<SubmissionGradedNotificationDTO?>(info));

        await _service.SendSubmissionGradedEmailAsync(501);

        var call = Assert.Single(_emailSender.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(IEmailSender.SendAsync));
        Assert.Contains(
            "No feedback",
            Assert.IsType<string>(call.GetArguments()[2]),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendSubmissionGradedEmailAsync_HtmlEncodesFeedback()
    {
        var info = NewGradedInfo();
        info.Feedback = "<script>alert('x')</script>";
        _assignmentRepository.GetSubmissionGradedNotificationAsync(501)
            .Returns(Task.FromResult<SubmissionGradedNotificationDTO?>(info));

        await _service.SendSubmissionGradedEmailAsync(501);

        var call = Assert.Single(_emailSender.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(IEmailSender.SendAsync));
        var body = Assert.IsType<string>(call.GetArguments()[2]);
        Assert.Contains("&lt;script&gt;", body, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", body, StringComparison.Ordinal);
    }

    private static SubmissionGradedNotificationDTO NewGradedInfo() => new()
    {
        SubmissionId = 501,
        StudentEmail = "student@example.com",
        StudentName = "samlee",
        SubjectName = "Embedded Systems",
        AssignmentName = "Chapter 3 exercise",
        Grade = 18.5m,
        MaxGrade = 20m,
        Feedback = "Good work, fix question 4."
    };

    private static AssignmentNotificationDTO NewInfo() => new()
    {
        AssignmentId = 10,
        EnrolledSubjectId = 4,
        SubjectName = "Embedded Systems",
        Name = "Chapter 3 exercise",
        Description = "Solve problems 1 to 10.",
        SubmissionType = SubmissionType.File,
        MaxGrade = 20m,
        DeadlineUtc = new DateTime(2026, 12, 20, 22, 0, 0, DateTimeKind.Utc)
    };
}
