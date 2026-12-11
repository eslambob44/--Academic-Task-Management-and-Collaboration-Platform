using DataAccess_Layer.Configurations;
using DataAccess_Layer.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class ApplicationDbContext : IdentityDbContext<IdentityUser<long>, IdentityRole<long>, long>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<SubjectDepartment> SubjectDepartments => Set<SubjectDepartment>();
    public DbSet<EnrolledSubject> EnrolledSubjects => Set<EnrolledSubject>();
    public DbSet<SubjectDoctorMember> SubjectDoctorMembers => Set<SubjectDoctorMember>();
    public DbSet<SubjectLeader> SubjectLeaders => Set<SubjectLeader>();
    public DbSet<StudentSubjectEnrollment> StudentSubjectEnrollments => Set<StudentSubjectEnrollment>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<FileRecord> FileRecords => Set<FileRecord>();
    public DbSet<DriveFolder> DriveFolders => Set<DriveFolder>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<AssignmentAiGradingPreference> AssignmentAiGradingPreferences => Set<AssignmentAiGradingPreference>();
    public DbSet<AssignmentAiGradingJob> AssignmentAiGradingJobs => Set<AssignmentAiGradingJob>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfiguration(new clsRefreshTokenConfiguration());
        builder.ApplyConfiguration(new clsStudentConfiguration());
        builder.ApplyConfiguration(new clsDoctorConfiguration());
        builder.ApplyConfiguration(new clsAdminConfiguration());
        builder.ApplyConfiguration(new clsDepartmentConfiguration());
        builder.ApplyConfiguration(new clsSubjectConfiguration());
        builder.ApplyConfiguration(new clsSubjectDepartmentConfiguration());
        builder.ApplyConfiguration(new clsEnrolledSubjectConfiguration());
        builder.ApplyConfiguration(new clsSubjectDoctorMemberConfiguration());
        builder.ApplyConfiguration(new clsSubjectLeaderConfiguration());
        builder.ApplyConfiguration(new clsStudentSubjectEnrollmentConfiguration());
        builder.ApplyConfiguration(new clsPasswordResetCodeConfiguration());
        builder.ApplyConfiguration(new clsFileRecordConfiguration());
        builder.ApplyConfiguration(new clsDriveFolderConfiguration());
        builder.ApplyConfiguration(new clsAssignmentConfiguration());
        builder.ApplyConfiguration(new clsAssignmentSubmissionConfiguration());
        builder.ApplyConfiguration(new clsAssignmentAiGradingPreferenceConfiguration());
        builder.ApplyConfiguration(new clsAssignmentAiGradingJobConfiguration());
    }
}
