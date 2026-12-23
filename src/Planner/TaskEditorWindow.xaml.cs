using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using Planner.Core;
using Planner.Core.Models;

namespace Planner;

public partial class TaskEditorWindow : Window
{
    private readonly PlannerDatabase _database;
    private readonly string _currentIdentity;
    private long? _taskId;
    private readonly ObservableCollection<TaskAttachment> _attachments = new();
    private readonly List<long> _removedAttachmentIds = new();

    public TaskEditorWindow(PlannerDatabase database, string currentIdentity, long? taskId)
    {
        InitializeComponent();
        _database = database;
        _currentIdentity = currentIdentity;
        _taskId = taskId;
        Title = taskId.HasValue ? "Aufgabe bearbeiten" : "Neue Aufgabe";

        var task = taskId.HasValue ? _database.GetTask(taskId.Value) : null;
        if (taskId.HasValue && task is null)
        {
            throw new InvalidOperationException("Die Aufgabe wurde nicht gefunden.");
        }

        var responsibles = _database.GetResponsibleUsers().ToList();
        foreach (var user in new[] { _currentIdentity, task?.Responsible })
        {
            if (!string.IsNullOrWhiteSpace(user) && !responsibles.Contains(user, StringComparer.OrdinalIgnoreCase))
            {
                responsibles.Add(user);
            }
        }

        ResponsibleBox.ItemsSource = responsibles;
        PriorityBox.ItemsSource = PlannerOptions.Priorities;
        TypeBox.ItemsSource = PlannerOptions.TaskTypes;
        StatusBox.ItemsSource = PlannerOptions.Statuses;

        TitleBox.Text = task?.Title ?? string.Empty;
        DescriptionBox.Text = task?.Description ?? string.Empty;
        ResponsibleBox.SelectedItem = task?.Responsible ?? _currentIdentity;
        PriorityBox.SelectedItem = task?.Priority ?? PlannerOptions.MiddlePriority;
        TypeBox.SelectedItem = task?.TaskType ?? PlannerOptions.DefaultTaskType;
        StatusBox.SelectedItem = task?.Status ?? PlannerOptions.DefaultStatus;
        DueDatePicker.SelectedDate = task?.DueDate;

        if (task is not null)
        {
            foreach (var attachment in _database.GetAttachments(task.Id))
            {
                _attachments.Add(attachment);
            }
        }

        AttachmentsGrid.ItemsSource = _attachments;
    }

    private void AddFileButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Datei anhängen", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        _attachments.Add(new TaskAttachment
        {
            TaskId = _taskId ?? 0,
            Name = Path.GetFileName(dialog.FileName),
            Kind = PlannerOptions.FileAttachment,
            Location = dialog.FileName
        });
    }

    private void AddLinkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!Uri.TryCreate(LinkBox.Text.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            MessageBox.Show(this, "Bitte einen gültigen HTTP- oder HTTPS-Link eingeben.", "Ungültiger Link", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _attachments.Add(new TaskAttachment
        {
            TaskId = _taskId ?? 0,
            Name = uri.Host,
            Kind = PlannerOptions.LinkAttachment,
            Location = uri.AbsoluteUri
        });
        LinkBox.Clear();
    }

    private void RemoveAttachmentButton_Click(object sender, RoutedEventArgs e)
    {
        if (AttachmentsGrid.SelectedItem is not TaskAttachment attachment)
        {
            return;
        }

        if (attachment.Id > 0)
        {
            _removedAttachmentIds.Add(attachment.Id);
        }

        _attachments.Remove(attachment);
    }

    private void AttachmentsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (AttachmentsGrid.SelectedItem is not TaskAttachment attachment || attachment.Id == 0)
        {
            return;
        }

        try
        {
            if (attachment.Kind == PlannerOptions.LinkAttachment)
            {
                Services.AttachmentOpener.OpenLink(attachment.Location);
            }
            else
            {
                Services.AttachmentOpener.OpenFile(_database.GetAttachmentFullPath(attachment));
            }
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Anhang konnte nicht geöffnet werden", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var task = _taskId.HasValue ? _database.GetTask(_taskId.Value) : null;
            if (_taskId.HasValue && task is null)
            {
                throw new InvalidOperationException("Die Aufgabe wurde nicht gefunden.");
            }

            task ??= new TaskItem();
            task.Title = TitleBox.Text.Trim();
            task.Description = DescriptionBox.Text.Trim();
            task.Responsible = ResponsibleBox.SelectedItem as string ?? string.Empty;
            task.Priority = PriorityBox.SelectedItem as string ?? PlannerOptions.MiddlePriority;
            task.TaskType = TypeBox.SelectedItem as string ?? PlannerOptions.DefaultTaskType;
            task.Status = StatusBox.SelectedItem as string ?? PlannerOptions.DefaultStatus;
            task.DueDate = DueDatePicker.SelectedDate;
            if (string.IsNullOrWhiteSpace(task.CreatedBy))
            {
                task.CreatedBy = _currentIdentity;
            }

            if (task.Id == 0)
            {
                _database.CreateTask(task);
                _taskId = task.Id;
                Title = "Aufgabe bearbeiten";
            }
            else
            {
                _database.UpdateTask(task);
            }

            foreach (var attachmentId in _removedAttachmentIds.Distinct().ToList())
            {
                _database.DeleteAttachment(attachmentId);
            }

            foreach (var pending in _attachments.Where(attachment => attachment.Id == 0).ToList())
            {
                var saved = pending.Kind == PlannerOptions.FileAttachment
                    ? _database.AddFileAttachment(task.Id, pending.Location)
                    : _database.AddLinkAttachment(task.Id, pending.Location, pending.Name);
                pending.Id = saved.Id;
                pending.StoragePath = saved.StoragePath;
                pending.Location = saved.Kind == PlannerOptions.LinkAttachment
                    ? saved.Location
                    : saved.StoragePath ?? string.Empty;
            }

            DialogResult = true;
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Speichern fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
