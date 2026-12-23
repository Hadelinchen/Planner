namespace Planner.Core.Models;

public sealed class TaskAttachment
{
    public long Id { get; set; }
    public long TaskId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = PlannerOptions.FileAttachment;
    public string Location { get; set; } = string.Empty;
    public string? StoragePath { get; set; }
    public DateTime CreatedAt { get; set; }
    public string DisplayLocation => Kind == PlannerOptions.LinkAttachment ? Location : StoragePath ?? Location;
}
