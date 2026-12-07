using Microsoft.EntityFrameworkCore;
using TaskFlow.API.Data;
using TaskFlow.API.DTOs;
using TaskFlow.API.Interfaces;
using TaskFlow.API.Models;
using TaskStatus = TaskFlow.API.Models.TaskStatus;

namespace TaskFlow.API.Services;

public class TaskService(AppDbContext db, ILogger<TaskService> logger, TimeProvider clock) : ITaskService
{
    public async Task<IReadOnlyList<TaskResponse>> GetAllAsync(TaskStatus? status, TaskPriority? priority, CancellationToken ct)
    {
        if (status.HasValue) ValidateEnum(status.Value);
        if (priority.HasValue) ValidateEnum(priority.Value);
        var query = db.Tasks.AsNoTracking();
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (priority.HasValue) query = query.Where(x => x.Priority == priority);
        return (await query.OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToList();
    }

    public async Task<TaskResponse> GetByIdAsync(int id, CancellationToken ct) => Map(await FindAsync(id, ct));

    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken ct)
    {
        var title = ValidateFields(request.Title, request.Description, request.Priority);
        var item = new TaskItem { Title = title, Description = request.Description,
            Priority = request.Priority, Status = TaskStatus.InProgress, CreatedAt = UtcNow() };
        db.Tasks.Add(item);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Task {TaskId} created", item.Id);
        return Map(item);
    }

    public async Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken ct)
    {
        var item = await FindAsync(id, ct);
        var title = ValidateFields(request.Title, request.Description, request.Priority);
        if (request.Status.HasValue) ValidateEnum(request.Status.Value);
        var status = request.Status ?? item.Status;
        if (status == TaskStatus.Completed && item.Status != TaskStatus.Completed)
            throw new ServiceException(409, "Use the completion endpoint to complete a task.");
        if (item.Status == TaskStatus.Completed && status != TaskStatus.Completed)
            throw new ServiceException(409, "Completed tasks cannot be reopened.");
        item.Title = title;
        item.Description = request.Description;
        item.Priority = request.Priority;
        item.Status = status;
        item.UpdatedAt = UtcNow();
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Task {TaskId} updated", id);
        return Map(item);
    }

    public async Task<TaskResponse> CompleteAsync(int id, CancellationToken ct)
    {
        // Conditional update also prevents concurrent completion requests from both succeeding.
        var now = UtcNow();
        var changed = await db.Tasks.Where(x => x.Id == id && x.Status != TaskStatus.Completed)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, TaskStatus.Completed)
                .SetProperty(x => x.CompletedAt, now).SetProperty(x => x.UpdatedAt, now), ct);
        if (changed == 0)
        {
            await FindAsync(id, ct);
            throw new ServiceException(409, "Task is already completed.");
        }
        logger.LogInformation("Task {TaskId} completed", id);
        // ExecuteUpdate bypasses the change tracker; read the persisted row, not a cached entity.
        return Map(await db.Tasks.AsNoTracking().SingleAsync(x => x.Id == id, ct));
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var item = await FindAsync(id, ct);
        db.Tasks.Remove(item);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Task {TaskId} deleted", id);
    }

    private async Task<TaskItem> FindAsync(int id, CancellationToken ct) =>
        await db.Tasks.SingleOrDefaultAsync(x => x.Id == id, ct)
        ?? throw new ServiceException(404, "Task not found.");

    private DateTime UtcNow() => clock.GetUtcNow().UtcDateTime;
    private static void ValidateEnum<T>(T value) where T : struct, Enum
    {
        if (!Enum.IsDefined(value)) throw new ServiceException(400, $"Invalid {typeof(T).Name}.");
    }

    private static string ValidateFields(string? title, string? description, TaskPriority priority)
    {
        var normalized = title?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length is < 3 or > 100)
            throw new ServiceException(400, "Title must contain between 3 and 100 characters after trimming.");
        if (description?.Length > 500) throw new ServiceException(400, "Description must not exceed 500 characters.");
        ValidateEnum(priority);
        return normalized;
    }

    private static TaskResponse Map(TaskItem x) => new(x.Id, x.Title, x.Description, x.Status,
        x.Priority, x.CreatedAt, x.UpdatedAt, x.CompletedAt);
}
