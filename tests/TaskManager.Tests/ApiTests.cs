using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;

namespace TaskManager.Tests;

/// <summary>Runs the real application pipeline against a throwaway database file.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.test";
    public const string AdminPassword = "test-only-admin-password";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"taskmanager-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_database}");
        builder.UseSetting("Jwt:Key", "test-only-signing-key-that-is-long-enough-0123456789");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "1000");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (File.Exists(_database)) File.Delete(_database);
    }
}

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private async Task<HttpClient> SignedInAsync(string? email = null, string? password = null)
    {
        var client = factory.CreateClient();
        var response = email is null
            ? await client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest("Test User", $"{Guid.NewGuid():N}@example.test", "a-long-test-password"))
            : await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password!));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private static SaveTaskRequest NewTask(string title) =>
        new(title, null, TaskState.Pending, TaskPriority.Low, null, null, null);

    [Theory]
    [InlineData("/api/tasks")]
    [InlineData("/api/dashboard")]
    [InlineData("/api/users/me")]
    public async Task Protected_endpoints_require_a_token(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Task_can_be_created_read_updated_and_deleted()
    {
        var client = await SignedInAsync();

        var created = await client.PostAsJsonAsync("/api/tasks", NewTask("Over HTTP"), Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var url = created.Headers.Location!.ToString();

        var update = NewTask("Renamed") with { Status = TaskState.Completed };
        (await client.PutAsJsonAsync(url, update, Json)).EnsureSuccessStatusCode();
        var task = await client.GetFromJsonAsync<TaskDto>(url, Json);
        Assert.Equal(("Renamed", TaskState.Completed), (task!.Title, task.Status));

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json);
        Assert.Equal(1, dashboard!.Completed);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_returns_400_with_field_errors()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync("/api/tasks", NewTask(""), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Contains("Title", problem!.Errors.Keys);
    }

    [Fact]
    public async Task Service_errors_become_problem_details()
    {
        var client = await SignedInAsync();

        var response = await client.GetAsync("/api/tasks/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("Task not found.", (await response.Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Title);
    }

    [Fact]
    public async Task Admin_endpoints_are_restricted_by_role()
    {
        var user = await SignedInAsync();
        var admin = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/users")).StatusCode);
        var category = new CreateCategoryRequest("Errands");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/categories", category)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/categories", category)).StatusCode);
    }

    [Fact]
    public async Task Export_downloads_a_file_that_imports_again()
    {
        var client = await SignedInAsync();
        await client.PostAsJsonAsync("/api/tasks", NewTask("Round trip"), Json);

        var export = await client.GetAsync("/api/tasks/export");
        Assert.Equal("tasks.json", export.Content.Headers.ContentDisposition!.FileName);

        var content = new StringContent(await export.Content.ReadAsStringAsync(),
            System.Text.Encoding.UTF8, "application/json");
        var imported = await client.PostAsync("/api/tasks/import", content);

        imported.EnsureSuccessStatusCode();
        Assert.Equal(1, (await imported.Content.ReadFromJsonAsync<ImportResult>(Json))!.Imported);
    }

    [Fact]
    public async Task A_role_change_invalidates_the_old_token()
    {
        var user = await SignedInAsync();
        var admin = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var me = await user.GetFromJsonAsync<UserDto>("/api/users/me", Json);

        (await admin.PutAsJsonAsync($"/api/users/{me!.Id}/role", new ChangeRoleRequest(Roles.Admin)))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/api/tasks");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task Health_endpoint_reports_the_database()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Too_many_login_attempts_are_rejected()
    {
        using var limited = factory.WithWebHostBuilder(
            builder => builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "2"));
        var client = limited.CreateClient();
        var attempt = new LoginRequest("nobody@example.test", "wrong-password");

        await client.PostAsJsonAsync("/api/auth/login", attempt);
        await client.PostAsJsonAsync("/api/auth/login", attempt);
        var third = await client.PostAsJsonAsync("/api/auth/login", attempt);

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }
}
