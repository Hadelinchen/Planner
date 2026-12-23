using Planner.Core;
using Planner.Core.Models;

var root = Path.Combine(Path.GetTempPath(), "PlannerSmokeTests", Guid.NewGuid().ToString("N"));

try
{
    const string admin = @"DOMAIN\admin";
    const string member = @"DOMAIN\member";
    var database = new PlannerDatabase(root, admin);
    Assert(database.GetUser(admin)?.IsAdmin == true, "Der erste Benutzer muss Administrator sein.");
    database.AddUser(member, "IT Member");
    Assert(database.GetUser(member)?.DisplayName == "IT Member", "Der eingeladene Benutzer muss gespeichert werden.");

    var memberDatabase = new PlannerDatabase(root, member);
    Assert(memberDatabase.GetUser(member)?.IsAdmin == false, "Eingeladene Benutzer dürfen nicht automatisch Administrator sein.");
    Assert(memberDatabase.GetUsers().Count == 2, "Beide Clients müssen dasselbe Team sehen.");

    var sourceFile = Path.Combine(root, "source.txt");
    File.WriteAllText(sourceFile, "Planner test attachment");
    var firstTask = new TaskItem
    {
        Title = "A Netzwerk prüfen",
        Description = "Smoke-Test-Aufgabe",
        Responsible = member,
        Priority = "Hoch",
        DueDate = DateTime.Today.AddDays(-1),
        TaskType = "Bug",
        Status = "Offen",
        CreatedBy = admin
    };
    database.CreateTask(firstTask);

    var secondTask = new TaskItem
    {
        Title = "Z Dokumentation aktualisieren",
        Description = "Zweite gemeinsame Aufgabe",
        Responsible = admin,
        Priority = "Niedrig",
        DueDate = DateTime.Today.AddDays(1),
        TaskType = "Dokumentation",
        Status = "Offen",
        CreatedBy = member
    };
    memberDatabase.CreateTask(secondTask);
    Assert(database.GetTasks(new PlannerFilter()).Count == 2, "Aufgaben müssen zwischen Clients geteilt werden.");

    var fileAttachment = database.AddFileAttachment(firstTask.Id, sourceFile);
    database.AddLinkAttachment(firstTask.Id, "https://example.com", "Beispiel");
    Assert(database.GetAttachments(firstTask.Id).Count == 2, "Datei- und Link-Anhänge müssen gespeichert werden.");

    var storedPath = database.GetAttachmentFullPath(fileAttachment);
    Assert(File.Exists(storedPath), "Die Anhangsdatei muss im zentralen Ordner liegen.");

    var myTasks = database.GetTasks(new PlannerFilter { OnlyMine = true, CurrentUser = member });
    Assert(myTasks.Count == 1 && myTasks[0].Id == firstTask.Id, "Der Filter 'Nur meine Aufgaben' muss funktionieren.");
    Assert(database.GetTasks(new PlannerFilter { Priority = "Hoch" }).Count == 1, "Der Prioritätsfilter muss funktionieren.");
    Assert(database.GetTasks(new PlannerFilter { TaskType = "Bug" }).Count == 1, "Der Aufgabenartfilter muss funktionieren.");
    Assert(database.GetTasks(new PlannerFilter { Responsible = admin }).Count == 1, "Der Verantwortlichenfilter muss funktionieren.");
    Assert(database.GetTasks(new PlannerFilter { OnlyOverdue = true }).Count == 1, "Der Filter für überfällige Aufgaben muss funktionieren.");

    var prioritySorted = database.GetTasks(new PlannerFilter { SortBy = "Priorität", Ascending = false });
    Assert(prioritySorted.Count == 2 && prioritySorted[0].Id == firstTask.Id, "Die Prioritätssortierung muss funktionieren.");
    var dueSorted = database.GetTasks(new PlannerFilter { SortBy = "Fälligkeit", Ascending = true });
    Assert(dueSorted.Count == 2 && dueSorted[0].Id == firstTask.Id, "Die Fälligkeitssortierung muss funktionieren.");
    var responsibleSorted = database.GetTasks(new PlannerFilter { SortBy = "Verantwortlich", Ascending = true });
    Assert(responsibleSorted.Count == 2 && responsibleSorted[0].Id == secondTask.Id, "Die Sortierung nach Verantwortlichem muss funktionieren.");
    var typeSorted = database.GetTasks(new PlannerFilter { SortBy = "Aufgabenart", Ascending = true });
    Assert(typeSorted.Count == 2 && typeSorted[0].Id == firstTask.Id, "Die Sortierung nach Aufgabenart muss funktionieren.");
    var titleSorted = database.GetTasks(new PlannerFilter { SortBy = "Titel", Ascending = true });
    Assert(titleSorted.Count == 2 && titleSorted[0].Id == firstTask.Id, "Die Titelsortierung muss funktionieren.");

    firstTask.Status = "Erledigt";
    database.UpdateTask(firstTask);
    Assert(database.GetTasks(new PlannerFilter { OnlyOverdue = true }).Count == 0, "Erledigte Aufgaben dürfen nicht überfällig erscheinen.");

    database.DeleteAttachment(fileAttachment.Id);
    Assert(!File.Exists(storedPath), "Das Entfernen eines Datei-Anhangs muss die gespeicherte Datei löschen.");
    database.DeleteTask(firstTask.Id);
    Assert(database.GetTask(firstTask.Id) is null, "Das Löschen einer Aufgabe muss funktionieren.");
    Assert(database.GetAttachments(firstTask.Id).Count == 0, "Das Löschen einer Aufgabe muss ihre Anhänge entfernen.");

    var settingsPath = Path.Combine(root, "settings.json");
    var settings = new PlannerSettings { CentralDirectory = root };
    settings.Save(settingsPath);
    Assert(PlannerSettings.Load(settingsPath).CentralDirectory == root, "Die Einstellungen müssen geladen werden können.");

    Console.WriteLine("Alle Planner-Smoke-Tests waren erfolgreich.");
}
finally
{
    if (Directory.Exists(root))
    {
        Directory.Delete(root, true);
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
