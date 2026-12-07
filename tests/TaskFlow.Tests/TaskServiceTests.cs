using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.API.Data;
using TaskFlow.API.DTOs;
using TaskFlow.API.Models;
using TaskFlow.API.Services;
using TaskStatus = TaskFlow.API.Models.TaskStatus;

namespace TaskFlow.Tests;

/// <summary>
/// Testes das regras de negócio do TaskService. Cada teste usa um banco SQLite
/// em memória próprio, isolado do banco da aplicação.
/// </summary>
public sealed class TaskServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly TaskService _service;
    private readonly CancellationToken _ct = CancellationToken.None;

    public TaskServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.Migrate();
        _service = new TaskService(_db, NullLogger<TaskService>.Instance, TimeProvider.System);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task CreateAsync_ValidTask_ReturnsPendingTaskWithId()
    {
        var created = await _service.CreateAsync(
            new CreateTaskRequest("  Preparar apresentação  ", "Slides do projeto", TaskPriority.High), _ct);

        Assert.True(created.Id > 0);
        Assert.Equal("Preparar apresentação", created.Title);
        Assert.Equal(TaskStatus.Pending, created.Status);
        Assert.Equal(TaskPriority.High, created.Priority);
        Assert.Null(created.CompletedAt);
        Assert.Equal(1, await _db.Tasks.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_WithoutTitle_ThrowsBadRequestAndDoesNotSave(string? title)
    {
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            _service.CreateAsync(new CreateTaskRequest(title, null), _ct));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(0, await _db.Tasks.CountAsync());
    }

    [Fact]
    public async Task GetByIdAsync_NonexistentTask_ThrowsNotFound()
    {
        var ex = await Assert.ThrowsAsync<ServiceException>(() => _service.GetByIdAsync(999, _ct));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateAsync_ExistingTask_ChangesFieldsAndSetsUpdatedAt()
    {
        var created = await _service.CreateAsync(new CreateTaskRequest("Tarefa original", null), _ct);

        var updated = await _service.UpdateAsync(created.Id,
            new UpdateTaskRequest("Tarefa revisada", "Nova descrição", TaskStatus.InProgress, TaskPriority.Low), _ct);

        Assert.Equal("Tarefa revisada", updated.Title);
        Assert.Equal("Nova descrição", updated.Description);
        Assert.Equal(TaskStatus.InProgress, updated.Status);
        Assert.Equal(TaskPriority.Low, updated.Priority);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task CompleteAsync_PendingTask_MarksAsCompleted()
    {
        var created = await _service.CreateAsync(new CreateTaskRequest("Concluir relatório", null), _ct);

        var completed = await _service.CompleteAsync(created.Id, _ct);

        Assert.Equal(TaskStatus.Completed, completed.Status);
        Assert.NotNull(completed.CompletedAt);
        var again = await Assert.ThrowsAsync<ServiceException>(() => _service.CompleteAsync(created.Id, _ct));
        Assert.Equal(409, again.StatusCode);
    }

    [Fact]
    public async Task DeleteAsync_ExistingTask_RemovesIt()
    {
        var created = await _service.CreateAsync(new CreateTaskRequest("Tarefa temporária", null), _ct);

        await _service.DeleteAsync(created.Id, _ct);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => _service.GetByIdAsync(created.Id, _ct));
        Assert.Equal(404, ex.StatusCode);
        Assert.Equal(0, await _db.Tasks.CountAsync());
    }
}
