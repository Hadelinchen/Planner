using System.Text.Json;

namespace Planner.Core;

public sealed class PlannerSettings
{
    public string CentralDirectory { get; set; } = string.Empty;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Planner",
        "settings.json");

    public static PlannerSettings Load(string? path = null)
    {
        var settingsPath = path ?? DefaultPath;
        if (!File.Exists(settingsPath))
        {
            return new PlannerSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<PlannerSettings>(File.ReadAllText(settingsPath)) ?? new PlannerSettings();
        }
        catch (JsonException)
        {
            return new PlannerSettings();
        }
        catch (IOException)
        {
            return new PlannerSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new PlannerSettings();
        }
    }

    public void Save(string? path = null)
    {
        var settingsPath = path ?? DefaultPath;
        var directory = Path.GetDirectoryName(settingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(settingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
