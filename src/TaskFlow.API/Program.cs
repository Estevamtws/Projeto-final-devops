using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskFlow.API.Data;
using TaskFlow.API.Interfaces;
using TaskFlow.API.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connection = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection is required."));
if (connection.DataSource != ":memory:" && !string.IsNullOrWhiteSpace(connection.DataSource))
{
    connection.DataSource = Path.GetFullPath(connection.DataSource, builder.Environment.ContentRootPath);
    Directory.CreateDirectory(Path.GetDirectoryName(connection.DataSource)!);
}
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection.ToString()));
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapControllers();
app.MapGet("/health", async (HealthCheckService healthChecks, CancellationToken ct) =>
{
    var report = await healthChecks.CheckHealthAsync(ct);
    return Results.Json(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString() })
    }, statusCode: report.Status == HealthStatus.Unhealthy ? 503 : 200);
}).WithName("Health").WithTags("Health").Produces(200).Produces(503);
app.MapGet("/api/version", () => Results.Ok(AppVersion.Current))
    .WithName("Version").WithTags("Version").Produces<AppVersion>(200);

try
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    app.Logger.LogInformation("TaskFlow {Version} (commit {Commit}) initialized in {Environment}",
        AppVersion.Current.Version, AppVersion.Current.Commit, app.Environment.EnvironmentName);
    await app.RunAsync();
}
catch (Exception exception)
{
    app.Logger.LogCritical(exception, "TaskFlow stopped unexpectedly");
    throw;
}

public partial class Program { }
