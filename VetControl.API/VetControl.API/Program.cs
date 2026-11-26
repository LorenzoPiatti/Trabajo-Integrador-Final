using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using VetControl.Application.Interfaces;
using VetControl.Application.Services;
using VetControl.Domain.Entities;
using VetControl.Domain.Enums;
using VetControl.Infrastructure.Data;
using VetControl.Infrastructure.Repositories;
using VetControl.Infrastructure.Services;
using VetControl.API.BackgroundServices;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();


builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(
        new DirectoryInfo(
            Path.Combine(
                builder.Environment.ContentRootPath,
                "DataProtectionKeys"
            )
        )
    );

builder.Services.AddDbContext<VetControlDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString(
            "DefaultConnection"
        ),
        sqlOptions =>
            sqlOptions.EnableRetryOnFailure()
    )
);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:5173",
                "http://localhost:5174"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddControllers();

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme
    )
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,

                ValidateAudience = true,

                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer =
                    builder.Configuration["Jwt:Issuer"],

                ValidAudience =
                    builder.Configuration["Jwt:Audience"],

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(
                            builder.Configuration["Jwt:Key"]!
                        )
                    )
            };
    });


builder.Services.AddAuthorization();


builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IPetRepository, PetRepository>();
builder.Services.AddScoped<IPetService, PetService>();

builder.Services.AddScoped<IOwnerRepository, OwnerRepository>();


builder.Services.AddScoped<IProfileService, ProfileService>();

builder.Services.AddScoped<
    IAppointmentRepository,
    AppointmentRepository
>();

builder.Services.AddScoped<
    IAppointmentService,
    AppointmentService
>();


builder.Services.AddScoped<
    IVaccineRepository,
    VaccineRepository
>();

builder.Services.AddScoped<
    IVaccineService,
    VaccineService
>();



builder.Services.AddScoped<
    IMedicalRecordRepository,
    MedicalRecordRepository
>();

builder.Services.AddScoped<
    IMedicalRecordService,
    MedicalRecordService
>();

builder.Services.AddScoped<
    IReminderRepository,
    ReminderRepository
>();

builder.Services.AddScoped<
    IReminderService,
    ReminderService
>();
builder.Services.AddHostedService<ReminderBackgroundService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();


var app = builder.Build();

await SeedInitialAdminAsync(
    app.Services,
    app.Configuration);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

app.UseAuthentication();

app.UseAuthorization();


app.MapControllers();

app.Run();

static async Task SeedInitialAdminAsync(
    IServiceProvider services,
    IConfiguration configuration)
{
    var enabled = string.Equals(
        configuration["SeedAdmin:Enabled"],
        "true",
        StringComparison.OrdinalIgnoreCase);

    var email =
        configuration["SeedAdmin:Email"]?.Trim();

    var password =
        configuration["SeedAdmin:Password"]?.Trim();

    if (!enabled ||
        string.IsNullOrWhiteSpace(email) ||
        string.IsNullOrWhiteSpace(password))
    {
        return;
    }

    var name =
        configuration["SeedAdmin:Name"]?.Trim();

    using var scope = services.CreateScope();

    var dbContext =
        scope.ServiceProvider
            .GetRequiredService<VetControlDbContext>();

    var normalizedEmail =
        email.ToLowerInvariant();

    var user =
        await dbContext.Users
            .FirstOrDefaultAsync(u =>
                u.Email.ToLower() == normalizedEmail);

    if (user is null)
    {
        await dbContext.Users.AddAsync(
            new User
            {
                Name = string.IsNullOrWhiteSpace(name)
                    ? "Administrador"
                    : name,
                Email = email,
                Password = password,
                Role = UserRole.Admin,
                Active = true,
                EmailVerified = true
            });
    }
    else
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            user.Name = name;
        }

        user.Role = UserRole.Admin;
        user.Active = true;
        user.EmailVerified = true;
    }

    await dbContext.SaveChangesAsync();
}
