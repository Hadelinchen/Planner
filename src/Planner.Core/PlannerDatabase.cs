using System.Data;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Planner.Core.Models;

namespace Planner.Core;

public sealed class PlannerDatabase
{
    private readonly string _connectionString;

    static PlannerDatabase()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    public PlannerDatabase(string centralDirectory, string currentUser)
    {
        if (string.IsNullOrWhiteSpace(centralDirectory))
        {
            throw new ArgumentException("Ein zentraler Ablageordner ist erforderlich.", nameof(centralDirectory));
        }

        CentralDirectory = Path.GetFullPath(centralDirectory);
        Directory.CreateDirectory(CentralDirectory);
        AttachmentsDirectory = Path.Combine(CentralDirectory, "attachments");
        Directory.CreateDirectory(AttachmentsDirectory);
        DatabasePath = Path.Combine(CentralDirectory, "planner.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Default,
            Pooling = true,
            DefaultTimeout = 5
        }.ToString();
        Initialize(currentUser);
    }

    public string CentralDirectory { get; }
    public string DatabasePath { get; }
    public string AttachmentsDirectory { get; }

    public PlannerUser? GetUser(string userName)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT UserName, DisplayName, IsAdmin, CreatedAt FROM Users WHERE UserName = $userName";
        command.Parameters.AddWithValue("$userName", userName);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadUser(reader) : null;
    }

    public IReadOnlyList<PlannerUser> GetUsers()
    {
        var users = new List<PlannerUser>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT UserName, DisplayName, IsAdmin, CreatedAt FROM Users ORDER BY IsAdmin DESC, DisplayName COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            users.Add(ReadUser(reader));
        }

        return users;
    }

    public void AddUser(string userName, string displayName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("Der Windows-Benutzername ist erforderlich.", nameof(userName));
        }

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Users (UserName, DisplayName, IsAdmin, CreatedAt) VALUES ($userName, $displayName, 0, $createdAt)";
        command.Parameters.AddWithValue("$userName", userName.Trim());
        command.Parameters.AddWithValue("$displayName", string.IsNullOrWhiteSpace(displayName) ? userName.Trim() : displayName.Trim());
        command.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public bool IsAdmin(string userName) => GetUser(userName)?.IsAdmin == true;

    public IReadOnlyList<string> GetResponsibleUsers()
    {
        var users = new List<string>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT UserName FROM Users
            UNION
            SELECT Responsible FROM Tasks WHERE Responsible <> ''
            ORDER BY 1 COLLATE NOCASE
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            users.Add(reader.GetString(0));
        }

        return users;
    }

    public IReadOnlyList<TaskItem> GetTasks(PlannerFilter filter)
    {
        var tasks = new List<TaskItem>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT t.Id, t.Title, t.Description, t.Responsible, t.Priority, t.DueDate,
                   t.TaskType, t.Status, t.CreatedBy, t.CreatedAt, t.UpdatedAt,
                   (SELECT COUNT(*) FROM Attachments a WHERE a.TaskId = t.Id) AS AttachmentCount
            FROM Tasks t
            WHERE ($id IS NULL OR t.Id = $id)
              AND ($search = '' OR t.Title LIKE $searchPattern OR t.Description LIKE $searchPattern)
              AND ($responsible = '' OR t.Responsible = $responsible)
              AND ($priority = '' OR t.Priority = $priority)
              AND ($taskType = '' OR t.TaskType = $taskType)
              AND ($status = '' OR t.Status = $status)
              AND ($onlyMine = 0 OR t.Responsible = $currentUser)
              AND ($onlyOverdue = 0 OR (t.DueDate IS NOT NULL AND t.DueDate < $today AND t.Status <> 'Erledigt'))
            ORDER BY {GetOrderBy(filter)}
            """;
        command.Parameters.AddWithValue("$id", filter.Id.HasValue ? (object)filter.Id.Value : DBNull.Value);
        command.Parameters.AddWithValue("$search", filter.Search);
        command.Parameters.AddWithValue("$searchPattern", $"%{filter.Search}%");
        command.Parameters.AddWithValue("$responsible", filter.Responsible);
        command.Parameters.AddWithValue("$priority", filter.Priority);
        command.Parameters.AddWithValue("$taskType", filter.TaskType);
        command.Parameters.AddWithValue("$status", filter.Status);
        command.Parameters.AddWithValue("$onlyMine", filter.OnlyMine ? 1 : 0);
        command.Parameters.AddWithValue("$onlyOverdue", filter.OnlyOverdue ? 1 : 0);
        command.Parameters.AddWithValue("$currentUser", filter.CurrentUser);
        command.Parameters.AddWithValue("$today", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            tasks.Add(ReadTask(reader));
        }

        return tasks;
    }

    public TaskItem? GetTask(long id) => GetTasks(new PlannerFilter { Id = id }).FirstOrDefault();

    public long CreateTask(TaskItem task)
    {
        ValidateTask(task);
        var now = DateTime.UtcNow;
        task.CreatedAt = now;
        task.UpdatedAt = now;
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Tasks (Title, Description, Responsible, Priority, DueDate, TaskType, Status, CreatedBy, CreatedAt, UpdatedAt)
            VALUES ($title, $description, $responsible, $priority, $dueDate, $taskType, $status, $createdBy, $createdAt, $updatedAt);
            SELECT last_insert_rowid();
            """;
        AddTaskParameters(command, task);
        command.Parameters.AddWithValue("$createdAt", now.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$updatedAt", now.ToString("O", CultureInfo.InvariantCulture));
        task.Id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        return task.Id;
    }

    public void UpdateTask(TaskItem task)
    {
        ValidateTask(task);
        task.UpdatedAt = DateTime.UtcNow;
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Tasks
            SET Title = $title,
                Description = $description,
                Responsible = $responsible,
                Priority = $priority,
                DueDate = $dueDate,
                TaskType = $taskType,
                Status = $status,
                UpdatedAt = $updatedAt
            WHERE Id = $id
            """;
        command.Parameters.AddWithValue("$id", task.Id);
        AddTaskParameters(command, task);
        command.Parameters.AddWithValue("$updatedAt", task.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        if (command.ExecuteNonQuery() == 0)
        {
            throw new InvalidOperationException("Die Aufgabe wurde nicht gefunden.");
        }
    }

    public void DeleteTask(long id)
    {
        var attachments = GetAttachments(id);
        using (var connection = OpenConnection())
        using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM Tasks WHERE Id = $id";
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
            transaction.Commit();
        }

        foreach (var attachment in attachments.Where(item => item.Kind == PlannerOptions.FileAttachment))
        {
            TryDeleteStoredFile(attachment);
        }
    }

    public IReadOnlyList<TaskAttachment> GetAttachments(long taskId)
    {
        var attachments = new List<TaskAttachment>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, TaskId, Name, Kind, Location, StoragePath, CreatedAt
            FROM Attachments WHERE TaskId = $taskId ORDER BY CreatedAt, Id
            """;
        command.Parameters.AddWithValue("$taskId", taskId);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            attachments.Add(ReadAttachment(reader));
        }

        return attachments;
    }

    public TaskAttachment AddFileAttachment(long taskId, string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Die ausgewählte Datei wurde nicht gefunden.", sourcePath);
        }

        var fullSourcePath = Path.GetFullPath(sourcePath);
        var taskDirectory = Path.Combine(AttachmentsDirectory, taskId.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(taskDirectory);
        var storageName = $"{Guid.NewGuid():N}_{SanitizeFileName(Path.GetFileName(fullSourcePath))}";
        var destination = Path.Combine(taskDirectory, storageName);
        File.Copy(fullSourcePath, destination, false);
        var attachment = new TaskAttachment
        {
            TaskId = taskId,
            Name = Path.GetFileName(fullSourcePath),
            Kind = PlannerOptions.FileAttachment,
            StoragePath = $"{taskId}/{storageName}",
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Attachments (TaskId, Name, Kind, Location, StoragePath, CreatedAt)
                VALUES ($taskId, $name, $kind, '', $storagePath, $createdAt);
                SELECT last_insert_rowid();
                """;
            AddAttachmentParameters(command, attachment);
            attachment.Id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            return attachment;
        }
        catch
        {
            TryDeleteFile(destination);
            throw;
        }
    }

    public TaskAttachment AddLinkAttachment(long taskId, string url, string? name = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Bitte einen gültigen HTTP- oder HTTPS-Link eingeben.", nameof(url));
        }

        var attachment = new TaskAttachment
        {
            TaskId = taskId,
            Name = string.IsNullOrWhiteSpace(name) ? uri.Host : name.Trim(),
            Kind = PlannerOptions.LinkAttachment,
            Location = uri.AbsoluteUri,
            CreatedAt = DateTime.UtcNow
        };
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Attachments (TaskId, Name, Kind, Location, StoragePath, CreatedAt)
            VALUES ($taskId, $name, $kind, $location, NULL, $createdAt);
            SELECT last_insert_rowid();
            """;
        AddAttachmentParameters(command, attachment);
        attachment.Id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        return attachment;
    }

    public void DeleteAttachment(long id)
    {
        TaskAttachment? attachment;
        using (var connection = OpenConnection())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT Id, TaskId, Name, Kind, Location, StoragePath, CreatedAt FROM Attachments WHERE Id = $id";
            command.Parameters.AddWithValue("$id", id);
            using var reader = command.ExecuteReader();
            attachment = reader.Read() ? ReadAttachment(reader) : null;
        }

        if (attachment is null)
        {
            return;
        }

        using (var connection = OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM Attachments WHERE Id = $id";
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
        }

        if (attachment.Kind == PlannerOptions.FileAttachment)
        {
            TryDeleteStoredFile(attachment);
        }
    }

    public string GetAttachmentFullPath(TaskAttachment attachment)
    {
        if (attachment.Kind != PlannerOptions.FileAttachment || string.IsNullOrWhiteSpace(attachment.StoragePath))
        {
            throw new InvalidOperationException("Der Anhang ist keine Datei.");
        }

        var root = Path.GetFullPath(AttachmentsDirectory);
        var relativePath = attachment.StoragePath.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Der Anhangspfad ist ungültig.");
        }

        return fullPath;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout=5000; PRAGMA foreign_keys=ON;";
        command.ExecuteNonQuery();
        return connection;
    }

    private void Initialize(string currentUser)
    {
        using var connection = OpenConnection();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Users (
                    UserName TEXT PRIMARY KEY COLLATE NOCASE,
                    DisplayName TEXT NOT NULL,
                    IsAdmin INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Tasks (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Title TEXT NOT NULL,
                    Description TEXT NOT NULL DEFAULT '',
                    Responsible TEXT NOT NULL COLLATE NOCASE,
                    Priority TEXT NOT NULL,
                    DueDate TEXT NULL,
                    TaskType TEXT NOT NULL,
                    Status TEXT NOT NULL,
                    CreatedBy TEXT NOT NULL,
                    CreatedAt TEXT NOT NULL,
                    UpdatedAt TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Attachments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    TaskId INTEGER NOT NULL,
                    Name TEXT NOT NULL,
                    Kind TEXT NOT NULL,
                    Location TEXT NOT NULL DEFAULT '',
                    StoragePath TEXT NULL,
                    CreatedAt TEXT NOT NULL,
                    FOREIGN KEY (TaskId) REFERENCES Tasks(Id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_Tasks_Responsible ON Tasks(Responsible);
                CREATE INDEX IF NOT EXISTS IX_Tasks_Priority ON Tasks(Priority);
                CREATE INDEX IF NOT EXISTS IX_Tasks_DueDate ON Tasks(DueDate);
                CREATE INDEX IF NOT EXISTS IX_Attachments_TaskId ON Attachments(TaskId);
                """;
            command.ExecuteNonQuery();
        }

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*) FROM Users";
        if (Convert.ToInt64(countCommand.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
        {
            using var insertCommand = connection.CreateCommand();
            insertCommand.CommandText = "INSERT INTO Users (UserName, DisplayName, IsAdmin, CreatedAt) VALUES ($userName, $displayName, 1, $createdAt)";
            insertCommand.Parameters.AddWithValue("$userName", currentUser);
            insertCommand.Parameters.AddWithValue("$displayName", currentUser);
            insertCommand.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            insertCommand.ExecuteNonQuery();
        }
    }

    private static string GetOrderBy(PlannerFilter filter)
    {
        var direction = filter.Ascending ? "ASC" : "DESC";
        return filter.SortBy switch
        {
            "Priorität" => $"CASE t.Priority WHEN 'Dringend' THEN 4 WHEN 'Hoch' THEN 3 WHEN 'Mittel' THEN 2 ELSE 1 END {direction}, t.Title COLLATE NOCASE ASC",
            "Verantwortlich" => $"t.Responsible COLLATE NOCASE {direction}, t.Title COLLATE NOCASE ASC",
            "Aufgabenart" => $"t.TaskType COLLATE NOCASE {direction}, t.Title COLLATE NOCASE ASC",
            "Status" => $"t.Status COLLATE NOCASE {direction}, t.Title COLLATE NOCASE ASC",
            "Titel" => $"t.Title COLLATE NOCASE {direction}",
            _ => $"CASE WHEN t.DueDate IS NULL THEN 1 ELSE 0 END ASC, t.DueDate {direction}, t.Title COLLATE NOCASE ASC"
        };
    }

    private static void ValidateTask(TaskItem task)
    {
        if (string.IsNullOrWhiteSpace(task.Title))
        {
            throw new ArgumentException("Ein Titel ist erforderlich.", nameof(task));
        }

        if (string.IsNullOrWhiteSpace(task.Responsible))
        {
            throw new ArgumentException("Eine verantwortliche Person ist erforderlich.", nameof(task));
        }

        if (!PlannerOptions.Priorities.Contains(task.Priority) ||
            !PlannerOptions.TaskTypes.Contains(task.TaskType) ||
            !PlannerOptions.Statuses.Contains(task.Status))
        {
            throw new ArgumentException("Priorität, Aufgabenart oder Status ist ungültig.", nameof(task));
        }
    }

    private static void AddTaskParameters(SqliteCommand command, TaskItem task)
    {
        command.Parameters.AddWithValue("$title", task.Title.Trim());
        command.Parameters.AddWithValue("$description", task.Description.Trim());
        command.Parameters.AddWithValue("$responsible", task.Responsible);
        command.Parameters.AddWithValue("$priority", task.Priority);
        command.Parameters.AddWithValue("$dueDate", task.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$taskType", task.TaskType);
        command.Parameters.AddWithValue("$status", task.Status);
        if (!command.Parameters.Contains("$createdBy"))
        {
            command.Parameters.AddWithValue("$createdBy", task.CreatedBy);
        }
    }

    private static TaskItem ReadTask(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Title = reader.GetString(1),
        Description = reader.GetString(2),
        Responsible = reader.GetString(3),
        Priority = reader.GetString(4),
        DueDate = ParseDate(reader.IsDBNull(5) ? null : reader.GetString(5)),
        TaskType = reader.GetString(6),
        Status = reader.GetString(7),
        CreatedBy = reader.GetString(8),
        CreatedAt = ParseDateTime(reader.GetString(9)),
        UpdatedAt = ParseDateTime(reader.GetString(10)),
        AttachmentCount = Convert.ToInt32(reader.GetValue(11), CultureInfo.InvariantCulture)
    };

    private static TaskAttachment ReadAttachment(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        TaskId = reader.GetInt64(1),
        Name = reader.GetString(2),
        Kind = reader.GetString(3),
        Location = reader.GetString(4),
        StoragePath = reader.IsDBNull(5) ? null : reader.GetString(5),
        CreatedAt = ParseDateTime(reader.GetString(6))
    };

    private static PlannerUser ReadUser(SqliteDataReader reader) => new()
    {
        UserName = reader.GetString(0),
        DisplayName = reader.GetString(1),
        IsAdmin = reader.GetInt64(2) == 1,
        CreatedAt = ParseDateTime(reader.GetString(3))
    };

    private static void AddAttachmentParameters(SqliteCommand command, TaskAttachment attachment)
    {
        command.Parameters.AddWithValue("$taskId", attachment.TaskId);
        command.Parameters.AddWithValue("$name", attachment.Name);
        command.Parameters.AddWithValue("$kind", attachment.Kind);
        command.Parameters.AddWithValue("$location", attachment.Location);
        command.Parameters.AddWithValue("$storagePath", attachment.StoragePath ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", attachment.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
    }

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static DateTime ParseDateTime(string value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date) ? date : DateTime.MinValue;

    private static string SanitizeFileName(string fileName)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\' }).ToHashSet();
        return new string(fileName.Select(character => invalidCharacters.Contains(character) ? '_' : character).ToArray());
    }

    private void TryDeleteStoredFile(TaskAttachment attachment)
    {
        try
        {
            TryDeleteFile(GetAttachmentFullPath(attachment));
        }
        catch (InvalidOperationException)
        {
        }
        catch (ArgumentException)
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
