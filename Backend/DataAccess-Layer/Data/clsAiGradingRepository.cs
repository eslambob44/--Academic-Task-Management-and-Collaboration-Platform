using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer.Data;

public class clsAiGradingRepository : IAiGradingRepository
{
    private readonly ApplicationDbContext _context;

    public clsAiGradingRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AiGradingSession?> GetActiveSessionAsync(Guid requestId)
    {
        return await _context.AiGradingSessions
            .FirstOrDefaultAsync(s => s.RequestId == requestId && 
                (s.Status == AiGradingSessionStatus.Pending || s.Status == AiGradingSessionStatus.Running));
    }

    public async Task<(bool Created, AiGradingSession? Session)> TryCreateSessionAsync(AiGradingSession session)
    {
        try
        {
            _context.AiGradingSessions.Add(session);
            await _context.SaveChangesAsync();
            return (true, session);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx && 
                                           (sqlEx.Number == 2601 || sqlEx.Number == 2627) && 
                                           sqlEx.Message.Contains("UX_AiGradingSessions_ActiveAssignment"))
        {
            return (false, null);
        }
    }

    public async Task<int> StopExpiredSessionsAsync(long assignmentId, DateTime thresholdUtc, DateTime nowUtc)
    {
        return await _context.AiGradingSessions
            .Where(s => s.AssignmentId == assignmentId && 
                        (s.Status == AiGradingSessionStatus.Pending || s.Status == AiGradingSessionStatus.Running) && 
                        s.ExpiresAtUtc < thresholdUtc)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.Status, AiGradingSessionStatus.Stopped)
                .SetProperty(s => s.CompletedAtUtc, nowUtc)
                .SetProperty(s => s.ErrorMessage, "Expired."));
    }

    public async Task<bool> TryStartSessionAsync(long sessionId, DateTime startedAtUtc)
    {
        var updated = await _context.AiGradingSessions
            .Where(s => s.Id == sessionId && s.Status == AiGradingSessionStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.Status, AiGradingSessionStatus.Running)
                .SetProperty(s => s.StartedAtUtc, startedAtUtc));
        
        return updated > 0;
    }

    public async Task<bool> IncrementGradedCountAsync(long sessionId)
    {
        var updated = await _context.AiGradingSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.GradedCount, s => s.GradedCount + 1));
        
        return updated > 0;
    }

    public async Task<bool> CompleteSessionAsync(long sessionId, DateTime completedAtUtc)
    {
        var updated = await _context.AiGradingSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.Status, AiGradingSessionStatus.Completed)
                .SetProperty(s => s.CompletedAtUtc, completedAtUtc));
        
        return updated > 0;
    }

    public async Task<bool> StopSessionAsync(long sessionId, DateTime completedAtUtc, string? errorMessage)
    {
        var updated = await _context.AiGradingSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.Status, AiGradingSessionStatus.Stopped)
                .SetProperty(s => s.CompletedAtUtc, completedAtUtc)
                .SetProperty(s => s.ErrorMessage, errorMessage));
        
        return updated > 0;
    }

    public async Task<AiGradingSession?> CompleteAndCreateNextSessionAsync(long completedSessionId, AiGradingSession next, DateTime completedAtUtc)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var updated = await _context.AiGradingSessions
                .Where(s => s.Id == completedSessionId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(s => s.Status, AiGradingSessionStatus.Completed)
                    .SetProperty(s => s.CompletedAtUtc, completedAtUtc));

            if (updated == 0)
            {
                await transaction.RollbackAsync();
                return null;
            }

            _context.AiGradingSessions.Add(next);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return next;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx && 
                                           (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            await transaction.RollbackAsync();
            return null;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<AiSubmissionTargetDTO>> GetUngradedTargetsAsync(long assignmentId, int take)
    {
        return await _context.AssignmentSubmissions
            .Where(s => s.AssignmentId == assignmentId && s.Grade == null && !s.Assignment!.IsDeleted && !s.Assignment.EnrolledSubject!.Subject!.IsDeleted)
            .OrderBy(s => s.Id)
            .Take(take)
            .Select(s => new AiSubmissionTargetDTO
            {
                SubmissionId = s.Id,
                StudentId = s.StudentId,
                StudentName = s.Student!.User!.UserName ?? string.Empty
            })
            .ToListAsync();
    }

    public async Task<int> CountRemainingUngradedAsync(long assignmentId)
    {
        return await _context.AssignmentSubmissions
            .CountAsync(s => s.AssignmentId == assignmentId && s.Grade == null && !s.Assignment!.IsDeleted);
    }

    public async Task<string?> GetDoctorEmailAsync(long doctorId)
    {
        return await _context.Doctors
            .Where(d => d.Id == doctorId && !d.IsDeleted)
            .Select(d => d.User!.Email)
            .FirstOrDefaultAsync();
    }

    public async Task<AiGradingPdfDataDTO?> GetAiGradingPdfDataAsync(Guid requestId)
    {
        var sessionInfo = await _context.AiGradingSessions
            .Where(s => s.RequestId == requestId)
            .Select(s => new { s.AssignmentId, s.Assignment!.Name, s.Assignment.MaxGrade, SubjectName = s.Assignment.EnrolledSubject!.Subject!.Name })
            .FirstOrDefaultAsync();

        if (sessionInfo == null) return null;

        var rows = await _context.AssignmentSubmissions
            .Where(s => s.AiGradingRequestId == requestId && s.Grade != null && s.AiGradedAtUtc != null)
            .OrderBy(s => s.Student!.User!.UserName)
            .ThenBy(s => s.StudentId)
            .Select(s => new StudentGradeRowDTO
            {
                StudentId = s.StudentId,
                StudentName = s.Student!.User!.UserName ?? string.Empty,
                Grade = s.Grade,
                IsGraded = true
            })
            .ToListAsync();

        return new AiGradingPdfDataDTO
        {
            SubjectName = sessionInfo.SubjectName,
            AssignmentName = sessionInfo.Name,
            MaxGrade = sessionInfo.MaxGrade,
            Rows = rows
        };
    }
}
