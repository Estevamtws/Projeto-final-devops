using Microsoft.EntityFrameworkCore;
using TaskFlow.API.Models;

namespace TaskFlow.API.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var task = modelBuilder.Entity<TaskItem>();
        task.HasKey(x => x.Id);
        task.Property(x => x.Title).HasMaxLength(100).IsRequired();
        task.Property(x => x.Description).HasMaxLength(500);
        task.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        task.Property(x => x.Priority).HasConversion<string>().HasMaxLength(10);
        // SQLite does not preserve DateTime.Kind; restore UTC when reading.
        task.Property(x => x.CreatedAt).HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        task.Property(x => x.UpdatedAt).HasConversion(v => v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        task.Property(x => x.CompletedAt).HasConversion(v => v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
    }
}
