namespace Planner.Core;

public static class PlannerOptions
{
    public const string MiddlePriority = "Mittel";
    public const string DefaultTaskType = "Aufgabe";
    public const string DefaultStatus = "Offen";
    public const string FileAttachment = "Datei";
    public const string LinkAttachment = "Link";

    public static IReadOnlyList<string> Priorities { get; } = new[] { "Niedrig", "Mittel", "Hoch", "Dringend" };
    public static IReadOnlyList<string> TaskTypes { get; } = new[] { "Aufgabe", "Bug", "Meeting", "Dokumentation", "Sonstiges" };
    public static IReadOnlyList<string> Statuses { get; } = new[] { "Offen", "In Arbeit", "Erledigt" };
    public static IReadOnlyList<string> SortOptions { get; } = new[] { "Fälligkeit", "Priorität", "Verantwortlich", "Aufgabenart", "Status", "Titel" };
}
