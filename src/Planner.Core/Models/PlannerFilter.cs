namespace Planner.Core.Models;

public sealed class PlannerFilter
{
    public long? Id { get; set; }
    public string Search { get; set; } = string.Empty;
    public string Responsible { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string TaskType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool OnlyMine { get; set; }
    public bool OnlyOverdue { get; set; }
    public string CurrentUser { get; set; } = string.Empty;
    public string SortBy { get; set; } = "Fälligkeit";
    public bool Ascending { get; set; } = true;
}
