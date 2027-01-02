using System.Security.Cryptography;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using TaskManager.Api.Data;
using TaskManager.Api.Entities;
using TaskManager.Api.Hubs;
using TaskManager.Api.Infrastructure;
using TaskManager.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logging) => logging
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddDatabase(builder.Configuration);

builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration("Jwt")
    .PostConfigure(jwt =>
    {
        // Development convenience only: a throwaway key, so no secret has to be committed.
        if (string.IsNullOrEmpty(jwt.Key) && builder.Environment.IsDevelopment())
            jwt.Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    })
    .Validate(jwt => jwt.Key.Length >= 32, "Jwt:Key must be set to at least 32 characters.")
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, options) =>
    {
        var jwt = options.Value;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        bearer.Events = new JwtBearerEvents
        {
            // Browsers cannot set headers on WebSockets, so SignalR sends the token in the query.
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    context.Token = token;
                return Task.CompletedTask;
            },
            // A token stays valid until it expires, so compare its role with the database
            // to make a demotion or removal take effect on the very next request.
            OnTokenValidated = async context =>
            {
                var caller = CurrentUser.From(context.Principal!);
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var role = await db.Users.Where(u => u.Id == caller.Id).Select(u => u.Role).SingleOrDefaultAsync();
                if (role != caller.Role)
                    context.Fail("The account has changed. Please log in again.");
            }
        };
    });
builder.Services.AddAuthorization();

var authPermitsPerMinute = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<TaskConnections>();
builder.Services.AddSingleton<IUserConnections>(services => services.GetRequiredService<TaskConnections>());
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<ITaskNotifier, SignalRTaskNotifier>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ITaskService, TaskService>();

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    return next(context);
});

// Serves the built React app when it has been copied to wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
// Drop live connections when their token expires instead of leaving them open.
app.MapHub<TaskHub>("/hubs/tasks", options => options.CloseOnAuthenticationExpiration = true);
app.MapFallbackToFile("{*path:regex(^(?!api|hubs).*$)}", "index.html");

await app.InitializeDatabaseAsync();
await app.RunAsync();

public partial class Program;
