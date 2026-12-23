namespace Planner.Core.Models;

public sealed class TaskItem
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Responsible { get; set; } = string.Empty;
    public string Priority { get; set; } = PlannerOptions.MiddlePriority;
    public DateTime? DueDate { get; set; }
    public string TaskType { get; set; } = PlannerOptions.DefaultTaskType;
    public string Status { get; set; } = PlannerOptions.DefaultStatus;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int AttachmentCount { get; set; }
}
