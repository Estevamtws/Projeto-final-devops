using TaskFlow.API.Models;
using TaskStatus = TaskFlow.API.Models.TaskStatus;

namespace TaskFlow.API.DTOs;

public record CreateTaskRequest(string? Title, string? Description, TaskPriority Priority = TaskPriority.Medium);
public record UpdateTaskRequest(string? Title, string? Description, TaskStatus? Status, TaskPriority Priority = TaskPriority.Medium);
public record TaskResponse(int Id, string Title, string? Description, TaskStatus Status,
    TaskPriority Priority, DateTime CreatedAt, DateTime? UpdatedAt, DateTime? CompletedAt);
