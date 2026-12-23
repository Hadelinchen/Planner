using System.Windows;
using Planner.Core;
using Planner.Core.Models;

namespace Planner;

public partial class SettingsWindow : Window
{
    private readonly PlannerDatabase? _database;
    private readonly bool _isAdmin;

    public SettingsWindow(PlannerSettings settings, string currentIdentity, PlannerDatabase? database, bool isSetup)
    {
        InitializeComponent();
        Settings = settings;
        _database = database;
        _isAdmin = isSetup || database?.IsAdmin(currentIdentity) == true;
        CentralPathBox.Text = settings.CentralDirectory;

        if (_database is null)
        {
            TeamPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            UsersGrid.ItemsSource = _database.GetUsers();
        }

        if (!_isAdmin)
        {
            CentralPathBox.IsReadOnly = true;
            SaveButton.Visibility = Visibility.Collapsed;
            InvitePanel.Visibility = Visibility.Collapsed;
            AdminHint.Text = "Nur Administratoren können den Ablageordner oder Teammitglieder verwalten.";
        }
    }

    public PlannerSettings Settings { get; }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var path = CentralPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show(this, "Bitte einen Ablageordner angeben.", "Ordner fehlt", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            Directory.CreateDirectory(path);
            Settings.CentralDirectory = Path.GetFullPath(path);
            DialogResult = true;
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Ordner konnte nicht verwendet werden", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void InviteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_database is null)
        {
            return;
        }

        try
        {
            _database.AddUser(InviteUserBox.Text, InviteDisplayNameBox.Text);
            InviteUserBox.Clear();
            InviteDisplayNameBox.Clear();
            UsersGrid.ItemsSource = _database.GetUsers();
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Benutzer konnte nicht eingeladen werden", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
