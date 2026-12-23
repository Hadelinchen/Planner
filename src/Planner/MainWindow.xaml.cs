using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Planner.Core;
using Planner.Core.Models;

namespace Planner;

public partial class MainWindow : Window
{
    private readonly string _currentIdentity = $"{Environment.UserDomainName}\\{Environment.UserName}";
    private PlannerSettings _settings = new();
    private PlannerDatabase? _database;
    private PlannerUser? _currentUser;
    private bool _loadingFilters;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = PlannerSettings.Load();
        if (string.IsNullOrWhiteSpace(_settings.CentralDirectory) || !Directory.Exists(_settings.CentralDirectory))
        {
            var setupWindow = new SettingsWindow(_settings, _currentIdentity, null, true) { Owner = this };
            if (setupWindow.ShowDialog() != true)
            {
                Close();
                return;
            }

            _settings = setupWindow.Settings;
            _settings.Save();
        }

        if (!OpenDatabase())
        {
            return;
        }

        LoadFilterOptions();
        LoadResponsibles();
        LoadTasks();
    }

    private bool OpenDatabase()
    {
        try
        {
            _database = new PlannerDatabase(_settings.CentralDirectory, _currentIdentity);
            _currentUser = _database.GetUser(_currentIdentity);
            if (_currentUser is null)
            {
                MessageBox.Show(
                    $"Der Windows-Benutzer '{_currentIdentity}' wurde nicht zum Planner eingeladen. Bitte einen Administrator kontaktieren.",
                    "Kein Planner-Zugriff",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                Close();
                return false;
            }

            WorkspaceText.Text = $"{_currentUser.DisplayName} · {_settings.CentralDirectory}";
            return true;
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Der zentrale Ablageordner konnte nicht verwendet werden.\n\n{exception.Message}",
                "Planner nicht verfügbar",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
            return false;
        }
    }

    private void LoadFilterOptions()
    {
        _loadingFilters = true;
        ResponsibleFilter.Items.Add("Alle");
        PriorityFilter.Items.Add("Alle");
        foreach (var priority in PlannerOptions.Priorities)
        {
            PriorityFilter.Items.Add(priority);
        }

        TypeFilter.Items.Add("Alle");
        foreach (var taskType in PlannerOptions.TaskTypes)
        {
            TypeFilter.Items.Add(taskType);
        }

        StatusFilter.Items.Add("Alle");
        foreach (var status in PlannerOptions.Statuses)
        {
            StatusFilter.Items.Add(status);
        }

        SortBox.ItemsSource = PlannerOptions.SortOptions;
        SortBox.SelectedItem = "Fälligkeit";
        PriorityFilter.SelectedItem = "Alle";
        TypeFilter.SelectedItem = "Alle";
        StatusFilter.SelectedItem = "Alle";
        ResponsibleFilter.SelectedItem = "Alle";
        _loadingFilters = false;
    }

    private void LoadResponsibles()
    {
        if (_database is null)
        {
            return;
        }

        _loadingFilters = true;
        var selected = ResponsibleFilter.SelectedItem as string;
        ResponsibleFilter.Items.Clear();
        ResponsibleFilter.Items.Add("Alle");
        foreach (var user in _database.GetResponsibleUsers())
        {
            ResponsibleFilter.Items.Add(user);
        }

        ResponsibleFilter.SelectedItem = selected is not null && ResponsibleFilter.Items.Contains(selected) ? selected : "Alle";
        _loadingFilters = false;
    }

    private void LoadTasks()
    {
        if (_database is null || _loadingFilters)
        {
            return;
        }

        try
        {
            var filter = new PlannerFilter
            {
                Search = SearchBox.Text.Trim(),
                Responsible = FilterValue(ResponsibleFilter),
                Priority = FilterValue(PriorityFilter),
                TaskType = FilterValue(TypeFilter),
                Status = FilterValue(StatusFilter),
                OnlyMine = OnlyMineCheck.IsChecked == true,
                OnlyOverdue = OverdueCheck.IsChecked == true,
                CurrentUser = _currentIdentity,
                SortBy = SortBox.SelectedItem as string ?? "Fälligkeit",
                Ascending = AscendingCheck.IsChecked == true
            };
            var tasks = _database.GetTasks(filter);
            TasksGrid.ItemsSource = tasks;
            TaskCountText.Text = $"{tasks.Count} Aufgabe(n) · Doppelklick öffnet die Aufgabe und deren Anhänge";
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, "Aufgaben konnten nicht geladen werden", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string FilterValue(ComboBox comboBox) =>
        comboBox.SelectedItem as string is { } value && value != "Alle" ? value : string.Empty;

    private void FilterChanged(object sender, RoutedEventArgs e) => LoadTasks();

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadResponsibles();
        LoadTasks();
    }

    private void NewButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null)
        {
            return;
        }

        var editor = new TaskEditorWindow(_database, _currentIdentity, null) { Owner = this };
        if (editor.ShowDialog() == true)
        {
            LoadResponsibles();
            LoadTasks();
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelectedTask();

    private void TasksGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedTask();

    private void EditSelectedTask()
    {
        if (_database is null || TasksGrid.SelectedItem is not TaskItem selected)
        {
            MessageBox.Show("Bitte zuerst eine Aufgabe auswählen.", "Keine Auswahl", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var editor = new TaskEditorWindow(_database, _currentIdentity, selected.Id) { Owner = this };
        if (editor.ShowDialog() == true)
        {
            LoadResponsibles();
            LoadTasks();
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null || TasksGrid.SelectedItem is not TaskItem selected)
        {
            MessageBox.Show("Bitte zuerst eine Aufgabe auswählen.", "Keine Auswahl", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            $"Die Aufgabe '{selected.Title}' und deren Anhänge löschen?",
            "Aufgabe löschen",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _database.DeleteTask(selected.Id);
            LoadResponsibles();
            LoadTasks();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, "Löschen fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null)
        {
            return;
        }

        var previousDirectory = _settings.CentralDirectory;
        var settingsWindow = new SettingsWindow(_settings, _currentIdentity, _database, false) { Owner = this };
        if (settingsWindow.ShowDialog() != true)
        {
            return;
        }

        _settings = settingsWindow.Settings;
        _settings.Save();
        if (!string.Equals(previousDirectory, _settings.CentralDirectory, StringComparison.OrdinalIgnoreCase) && !OpenDatabase())
        {
            return;
        }

        WorkspaceText.Text = $"{_currentUser?.DisplayName} · {_settings.CentralDirectory}";
        LoadResponsibles();
        LoadTasks();
    }
}
