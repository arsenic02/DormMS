using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using DormMS.Server.Services.Interfaces;
using DormMS.Server.Services.Implementations;
using DormMS.Server.Repositories.Interfaces;
using DormMS.Server.Repositories.Implementations;
using DormMS.Server.Models;
using QuestPDF.Infrastructure;
using QuestPDF.Drawing;
using DormMS.Server.Services;
using DormMS.Server.Repositories;
using Npgsql;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>() ?? new JwtSettings();
if (string.IsNullOrWhiteSpace(jwtSettings.Key))
{
    throw new InvalidOperationException(
        "JWT key is missing. Configure JwtSettings:Key in environment variables (JwtSettings__Key).");
}

builder.Services.AddAuthentication(x =>
{
    x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    x.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(x =>
{
    x.MapInboundClaims = false;
    x.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
        RoleClaimType = ClaimTypes.Role,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOrDormManager", policy =>
     policy.RequireRole("Admin", "DormManager"));
});
builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var dataSourceBuilder = new NpgsqlDataSourceBuilder(
    builder.Configuration.GetConnectionString("DefaultConnection"));
dataSourceBuilder.UseVector();
var dataSource = dataSourceBuilder.Build();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(dataSource,o=>o.UseVector()));
// builder.Services.AddDbContext<AppDbContext>(options =>
//     options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));


builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IDormRepository, DormRepository>();
builder.Services.AddScoped<IDormService, DormService>();
builder.Services.AddScoped<IDormitoryRoomRepository, DormitoryRoomRepository>();
builder.Services.AddScoped<IDormitoryRoomService, DormitoryRoomService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();
builder.Services.AddScoped<IAssignmentRepository, AssignmentRepository>();
builder.Services.AddScoped<IRankingResultRepository, RankingResultRepository>();
builder.Services.AddScoped<ICompetitionRepository, CompetitionRepository>();
builder.Services.AddScoped<ICompetitionService, CompetitionService>();
builder.Services.AddScoped<ICompetitionApplicationRepository, CompetitionApplicationRepository>();
builder.Services.AddScoped<ICompetitionApplicationService, CompetitionApplicationService>();
builder.Services.AddScoped<IDocumentGenerationService, DocumentGenerationService>();
builder.Services.AddScoped<IRoomSwapRequestRepository, RoomSwapRequestRepository>();
builder.Services.AddScoped<IRoomSwapRequestService, RoomSwapRequestService>();
builder.Services.AddScoped<IMoveOutRequestRepository, MoveOutRequestRepository>();
builder.Services.AddScoped<IMoveOutRequestService, MoveOutRequestService>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IDormManagerRepository, DormManagerRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ILaundryRepository, LaundryRepository>();
builder.Services.AddScoped<ILaundryService, LaundryService>();
builder.Services.AddScoped<IKnowledgeBaseService, KnowledgeBaseService>();
builder.Services.AddScoped<IKnowledgeBaseRepository, KnowledgeBaseRepository>();
builder.Services.AddSingleton<IEmbeddingService, EmbeddingService>();

var app = builder.Build();

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

QuestPDF.Drawing.FontManager.RegisterFont(
    File.OpenRead(Path.Combine(builder.Environment.WebRootPath, "fonts", "DejaVuSans.ttf")));
QuestPDF.Drawing.FontManager.RegisterFont(
    File.OpenRead(Path.Combine(builder.Environment.WebRootPath, "fonts", "DejaVuSans-Bold.ttf")));

//automatska primena migracije pre seedovanja podataka
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

await app.Services.SeedDefaultUsersAsync(builder.Configuration);
// Demo podaci se seeduju samo kada je Seed:DemoData = true (vidi appsettings.Development.json / docker-compose).
await DormMS.Server.Seed.DemoDataSeeder.SeedDemoDataAsync(app.Services, builder.Configuration);
await app.Services.SeedKnowledgeBaseAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Eksterna putanja za upload-ovane dokumente (van projekta, van dotnet watch praćenja)
var uploadsPath = Path.GetFullPath(Path.Combine(
    app.Environment.ContentRootPath,
    app.Configuration["FileStorage:UploadsPath"] ?? "../DormMS-Uploads"));

Directory.CreateDirectory(uploadsPath);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseCors("AllowReact");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
