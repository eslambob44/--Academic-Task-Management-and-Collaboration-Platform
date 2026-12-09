using api_layer.Authorization;
using Business_Layer;
using Business_Layer.Constants;
using Business_Layer.Interfaces;
using Business_Layer.Options;
using Business_Layer.Services;
using Business_Layer.Utilities;
using DataAccess_Layer;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Data;
using DataAccess_Layer.Interfaces;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Hangfire.SqlServer; 

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://127.0.0.1:5500", "http://localhost:5500")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Add services to the container.
builder.Services.AddDataProtection();
builder.Services.AddHttpContextAccessor();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentityCore<IdentityUser<long>>(options =>
    {
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.User.RequireUniqueEmail = true;

        options.SignIn.RequireConfirmedEmail = true;
        options.SignIn.RequireConfirmedPhoneNumber = false;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(3);
    })
    .AddRoles<IdentityRole<long>>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddUserValidator<clsUserNameValidator>()
    .AddSignInManager();

builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var userIdentifier = httpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? httpContext.Connection.RemoteIpAddress?.ToString()
                             ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            userIdentifier,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 1000,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.AddPolicy("AuthPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            clientIp,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync("{\"errorCode\":\"RateLimitExceeded\",\"description\":\"Too many requests. Please try again later.\"}", cancellationToken);
    };
});

builder.Services.Configure<clsJwtSettings>(builder.Configuration.GetSection("JwtSettings"));
builder.Services.Configure<clsEmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<clsPasswordResetSettings>(builder.Configuration.GetSection("PasswordReset"));
builder.Services.Configure<clsEmailConfirmationSettings>(builder.Configuration.GetSection("EmailConfirmation"));
builder.Services.Configure<clsAdminSeedSettings>(builder.Configuration.GetSection("Admin"));
builder.Services.Configure<clsAiGradingSettings>(builder.Configuration.GetSection("AiGrading"));
builder.Services.Configure<clsGoogleDriveSettings>(builder.Configuration.GetSection("GoogleDrive"));
builder.Services.Configure<clsFileSettings>(builder.Configuration.GetSection("FileSettings"));
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(
    o => o.MultipartBodyLengthLimit = 26_214_400 + 1_048_576);

builder.Services.AddScoped<IEmailSender, clsMailKitEmailSender>();

builder.Services.AddScoped<IRefreshTokenRepository, clsRefreshTokenRepository>();
builder.Services.AddScoped<IStudentRepository, clsStudentRepository>();
builder.Services.AddScoped<IDoctorRepository, clsDoctorRepository>();
builder.Services.AddScoped<IAdminRepository, clsAdminRepository>();
builder.Services.AddScoped<IDepartmentRepository, clsDepartmentRepository>();
builder.Services.AddScoped<IPasswordResetRepository, clsPasswordResetRepository>();
builder.Services.AddScoped<IPasswordResetService, clsPasswordResetService>();
builder.Services.AddScoped<IEmailConfirmationLinkFactory, clsEmailConfirmationLinkFactory>();
builder.Services.AddScoped<IEmailConfirmationService, clsEmailConfirmationService>();
builder.Services.AddScoped<IDriveService, clsGoogleDriveService>();
builder.Services.AddScoped<IStudentRegistrationService, clsStudentRegistrationService>();
builder.Services.AddScoped<IDoctorRegistrationService, clsDoctorRegistrationService>();

builder.Services.AddScoped<IProfile, clsStudent>();
builder.Services.AddScoped<IStudent, clsStudent>();
builder.Services.AddScoped<IProfile, clsDoctor>();
builder.Services.AddScoped<IDoctor, clsDoctor>();
builder.Services.AddScoped<IProfile, clsAdmin>();
builder.Services.AddScoped<IAdmin, clsAdmin>();
builder.Services.AddScoped<IDepartment, clsDepartment>();
builder.Services.AddScoped<IAuthService, clsAuthService>();
builder.Services.AddScoped<clsAdmin>();
builder.Services.AddScoped<ITokenService, clsTokenService>();
builder.Services.AddScoped<ISubjectRepository, clsSubjectRepository>();
builder.Services.AddScoped<ISubject, clsSubject>();
builder.Services.AddScoped<IEnrolledSubject, clsEnrolledSubject>();
builder.Services.AddScoped<IDriveFolderRepository, clsDriveFolderRepository>();
builder.Services.AddScoped<IFileRecordRepository, clsFileRecordRepository>();
builder.Services.AddScoped<IAssignmentRepository, clsAssignmentRepository>();
builder.Services.AddScoped<IFileRecordRepository, clsFileRecordRepository>();
builder.Services.AddScoped<IAssignmentService, clsAssignmentService>();
builder.Services.AddScoped<IAssignmentNotificationService, clsAssignmentNotificationService>();
builder.Services.AddScoped<IAiGradingRepository, clsAiGradingRepository>();
builder.Services.AddScoped<IAiGradingService, clsAiGradingService>();
builder.Services.AddHttpClient<clsOpenRouterAssignmentGrader>((sp, client) =>
    {
        var aiSettings = sp.GetRequiredService<IOptions<clsAiGradingSettings>>().Value;
        if (!string.IsNullOrWhiteSpace(aiSettings.BaseUrl))
            client.BaseAddress = new Uri(aiSettings.BaseUrl.TrimEnd('/') + "/");
        var timeoutSeconds = aiSettings.RequestTimeoutSeconds > 0 ? aiSettings.RequestTimeoutSeconds : 150;
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds + 30);
    });

builder.Services.AddScoped<IAssignmentGrader>(sp =>
    {
        var aiSettings = sp.GetRequiredService<IOptions<clsAiGradingSettings>>().Value;
        return string.Equals(aiSettings.Provider, "OpenRouter", StringComparison.OrdinalIgnoreCase)
            ? sp.GetRequiredService<clsOpenRouterAssignmentGrader>()
            : new clsStubAssignmentGrader();
    });
builder.Services.AddScoped<IAiGradingJob, clsAiGradingJob>();
builder.Services.AddScoped<clsTimeProvider>();
builder.Services.AddScoped<IPdfGenerationService, clsPdfGenerationService>();
builder.Services.AddScoped<IEnrollmentNotificationService, clsEnrollmentNotificationService>();
builder.Services.AddScoped<IFileService, clsFileService>();
builder.Services.AddScoped<IDoctorManagementService, clsDoctorManagementService>();
builder.Services.AddScoped<IAdminAccountService, clsAdminAccountService>();
builder.Services.AddScoped<IBackgroundJobClient,BackgroundJobClient>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["JwtSettings:SigningKey"]!)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddSingleton<IAuthorizationHandler, clsNotDeletedHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("NotDeleted", policy =>
        policy.Requirements.Add(new clsNotDeletedRequirement()));
    options.AddPolicy("AdminOrNotDeletedDoctor", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            context.User.IsInRole(clsSystemRoles.Admin) ||
            (context.User.IsInRole(clsSystemRoles.Doctor) &&
             bool.TryParse(
                 context.User.FindFirst(clsTokenClaims.IsDeleted)?.Value,
                 out var isDeleted) &&
             !isDeleted));
    });
});

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Enter a valid JWT access token."
        };

        return Task.CompletedTask;
    });

    options.AddOperationTransformer((operation, context, _) =>
    {
        var endpointMetadata = context.Description.ActionDescriptor.EndpointMetadata;
        var allowsAnonymous = endpointMetadata?.OfType<IAllowAnonymous>().Any() == true;
        var requiresAuthorization = endpointMetadata?.OfType<IAuthorizeData>().Any() == true;

        if (requiresAuthorization && !allowsAnonymous)
        {
            operation.Security ??= new List<OpenApiSecurityRequirement>();
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                }] = Array.Empty<string>()
            });
        }

        return Task.CompletedTask;
    });
});


builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add the processing server (if this service executes jobs)
builder.Services.AddHangfireServer();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<long>>>();
    await clsRoleSeeder.SeedAsync(roleManager);

    var admin = scope.ServiceProvider.GetRequiredService<clsAdmin>();
    var adminSeedSettings = scope.ServiceProvider.GetRequiredService<IOptions<clsAdminSeedSettings>>();
    await clsAdminSeeder.SeedAsync(admin, adminSeedSettings);

    var recurringJobManager = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    recurringJobManager.AddOrUpdate<IFileService>(
        "cleanup-unused-files",
        service => service.DeleteUnusedFilesAsync(CancellationToken.None),
        Cron.Minutely);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.SwaggerEndpoint("/openapi/v1.json", "Academic Task API v1");
        options.DocumentTitle = "Academic Task API";
    });
}

app.UseHttpsRedirection();
app.UseCors("AllowFrontend");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
