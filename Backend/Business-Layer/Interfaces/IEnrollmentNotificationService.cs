using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Business_Layer.Interfaces;

public interface IEnrollmentNotificationService
{
    Task SendAcceptanceEmailsAsync(IReadOnlyList<long> enrollmentIds, CancellationToken cancellationToken = default);
}