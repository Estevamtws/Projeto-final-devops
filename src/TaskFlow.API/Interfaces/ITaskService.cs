using TaskFlow.API.DTOs;
using TaskFlow.API.Models;
using TaskStatus = TaskFlow.API.Models.TaskStatus;

namespace TaskFlow.API.Interfaces;

public interface ITaskService
{
    Task<IReadOnlyList<TaskResponse>> GetAllAsync(TaskStatus? status, TaskPriority? priority, CancellationToken ct);
    Task<TaskResponse> GetByIdAsync(int id, CancellationToken ct);
    Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken ct);
    Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken ct);
    Task<TaskResponse> CompleteAsync(int id, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}
