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
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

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
        builder.ApplyConfiguration(new clsPasswordResetCodeConfiguration());
    }
}
