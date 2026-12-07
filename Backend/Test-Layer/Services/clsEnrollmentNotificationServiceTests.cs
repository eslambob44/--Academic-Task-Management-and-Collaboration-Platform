using System.Collections.Generic;
using System.Threading;
using Business_Layer.Interfaces;
using Business_Layer.Services;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsEnrollmentNotificationServiceTests
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly IEmailSender _emailSender;
    private readonly clsEnrollmentNotificationService _service;

    public clsEnrollmentNotificationServiceTests()
    {
        _subjectRepository = Substitute.For<ISubjectRepository>();
        _emailSender = Substitute.For<IEmailSender>();
        _service = new clsEnrollmentNotificationService(_subjectRepository, _emailSender);
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_DoesNothing_WhenEnrollmentIdsIsNull()
    {
        await _service.SendAcceptanceEmailsAsync(null!);

        await _subjectRepository.DidNotReceive()
            .GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_DoesNothing_WhenEnrollmentIdsIsEmpty()
    {
        await _service.SendAcceptanceEmailsAsync(new List<long>());

        await _subjectRepository.DidNotReceive()
            .GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_DoesNothing_WhenRepositoryReturnsNull()
    {
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(null!));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L, 2L });

        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_DoesNothing_WhenRepositoryReturnsEmpty()
    {
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(Array.Empty<EnrollmentAcceptanceNotificationDTO>()));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L, 2L });

        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_DoesNothing_WhenNoConfirmedEmails()
    {
        var notifications = new List<EnrollmentAcceptanceNotificationDTO>
        {
            new() { StudentEmail = "  ", SubjectName = "Subject A" },
            new() { StudentEmail = null, SubjectName = "Subject B" },
        };
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(notifications));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L, 2L });

        await _emailSender.DidNotReceive()
            .SendBccAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_SendsOneBccEmail_WithAllDistinctRecipientsAndSubjects()
    {
        var notifications = new List<EnrollmentAcceptanceNotificationDTO>
        {
            new() { StudentEmail = "student1@example.com", SubjectName = "Subject A" },
            new() { StudentEmail = "student2@example.com", SubjectName = "Subject B" },
            new() { StudentEmail = "student1@example.com", SubjectName = "Subject A" }, // duplicate email and subject
            new() { StudentEmail = "student3@example.com", SubjectName = "Subject A" },
        };
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(notifications));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L, 2L, 3L });

        await _emailSender.Received(1).SendBccAsync(
            Arg.Is<IReadOnlyList<string>>(emails =>
                emails.Count == 3 &&
                emails.Contains("student1@example.com") &&
                emails.Contains("student2@example.com") &&
                emails.Contains("student3@example.com")),
            Arg.Is<string>(s => s == "Enrollment accepted"),
            Arg.Is<string>(b =>
                b.Contains("<li>Subject A</li>") &&
                b.Contains("<li>Subject B</li>") &&
                !b.Contains("student1") && // not personalized
                b.Contains("subject(s):")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_HtmlEncodesSubjectNames()
    {
        var notifications = new List<EnrollmentAcceptanceNotificationDTO>
        {
            new() { StudentEmail = "student@example.com", SubjectName = "Subject <script>alert(1)</script>" },
        };
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(notifications));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L });

        await _emailSender.Received(1).SendBccAsync(
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<string>(),
            Arg.Is<string>(b => b.Contains("&lt;script&gt;alert(1)&lt;/script&gt;")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAcceptanceEmailsAsync_SortsSubjectNamesAlphabetically()
    {
        var notifications = new List<EnrollmentAcceptanceNotificationDTO>
        {
            new() { StudentEmail = "student@example.com", SubjectName = "Zebra" },
            new() { StudentEmail = "student@example.com", SubjectName = "Alpha" },
            new() { StudentEmail = "student@example.com", SubjectName = "Beta" },
        };
        _subjectRepository.GetAcceptanceNotificationInfoAsync(Arg.Any<IReadOnlyList<long>>())
            .Returns(Task.FromResult<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>>(notifications));

        await _service.SendAcceptanceEmailsAsync(new[] { 1L });

        await _emailSender.Received(1).SendBccAsync(
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<string>(),
            Arg.Is<string>(b =>
                b.IndexOf("<li>Alpha</li>") < b.IndexOf("<li>Beta</li>") &&
                b.IndexOf("<li>Beta</li>") < b.IndexOf("<li>Zebra</li>")),
            Arg.Any<CancellationToken>());
    }
}