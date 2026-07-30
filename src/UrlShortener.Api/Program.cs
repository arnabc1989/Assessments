using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using UrlShortener.Api.Data;
using UrlShortener.Api.Services;
using UrlShortener.Api.Agent;
using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Add CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("Location", "Content-Disposition");
    });
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "URL Shortener API",
        Version = "v1.0",
        Description = "A RESTful API for creating, managing, and tracking shortened URLs with support for custom aliases and expiration times.",
        Contact = new OpenApiContact
        {
            Name = "URL Shortener Team",
            Email = "support@urlshortener.local"
        },
        License = new OpenApiLicense
        {
            Name = "MIT",
            Url = new Uri("https://opensource.org/licenses/MIT")
        }
    });

    // Include XML documentation from the assembly
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    // Add security definition for future authentication
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        Description = "JWT Authorization header using the Bearer scheme."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] { }
        }
    });
});

var conn = builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=shortener.db";
builder.Services.AddDbContext<AppDbContext>(opt => opt.UseSqlite(conn));

builder.Services.AddScoped<IUrlService, UrlService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<PolicyGuardrail>();
builder.Services.AddSingleton<AuditLogger>();
builder.Services.AddSingleton<HumanApprovalGate>();
builder.Services.AddSingleton<ReliabilityMetrics>();
builder.Services.AddSingleton<AgentOrchestrator>();

// Reliability: rate limiting on the redirect hot path and shorten endpoint (per SPEC Ambiguity A1 decision)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));
});

// Reliability: health checks report DB connectivity (per SPEC Ambiguity A1 decision)
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// CRITICAL: Apply CORS BEFORE everything else, including routing
app.UseCors("AllowAll");

// Skip HTTPS redirection in Development: launchSettings.json binds both an http and an https
// URL, and redirecting http -> https mid-request breaks CORS preflight for Swagger UI's
// "Try it out" (the scheme change during the redirect makes browsers abort the fetch with
// "Failed to fetch" / "URL scheme must be 'http' or 'https' for CORS request").
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger(options =>
    {
        options.RouteTemplate = "swagger/{documentName}/swagger.json";
    });
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "URL Shortener API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "URL Shortener API - Swagger UI";
        options.DefaultModelsExpandDepth(1);
        options.DefaultModelExpandDepth(1);
        options.DisplayOperationId();
    });
}
else
{
    // In production, you might want to disable Swagger or require authentication
    // Uncomment the lines below to disable Swagger in production:
    // app.UseSwagger();
    // app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "v1"));
}

app.MapControllers();
app.MapHealthChecks("/healthz");

app.Run();
