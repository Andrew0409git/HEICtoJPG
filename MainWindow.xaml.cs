using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using HeicToJpg.Models;
using HeicToJpg.Services;

namespace HeicToJpg;

public partial class MainWindow : Window
{
    private const int MaxFiles = 30;
    public ObservableCollection<FileItem> Files { get; } = new();

    private readonly Forms.NotifyIcon _trayIcon;
    private bool _allowExit;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Выход", null, (_, _) => ExitApplication());

        _trayIcon = new Forms.NotifyIcon
        {
            Text = "HEIC → JPG",
            Icon = System.Drawing.SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

        UpdateUi();
    }

    private void ChooseFiles_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Выберите HEIC-файлы",
            Filter = "HEIC / HEIF (*.heic;*.heif)|*.heic;*.heif",
            Multiselect = true
        };

        if (dialog.ShowDialog(this) == true)
            AddFiles(dialog.FileNames);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            AddFiles(paths);
    }

    private void AddFiles(IEnumerable<string> paths)
    {
        var added = 0;
        var rejected = 0;

        foreach (var path in paths)
        {
            if (Files.Count >= MaxFiles) { rejected++; continue; }
            if (!File.Exists(path)) continue;

            var ext = Path.GetExtension(path);
            if (!ext.Equals(".heic", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".heif", StringComparison.OrdinalIgnoreCase))
                continue;

            if (Files.Any(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            Files.Add(new FileItem(path));
            added++;
        }

        UpdateUi();

        if (rejected > 0)
            MessageBox.Show(this, $"Лимит — {MaxFiles} файлов. Остальные не добавлены.",
                "Достигнут лимит", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void ConvertAll_Click(object sender, RoutedEventArgs e)
    {
        await ConvertItemsAsync(Files.ToList());
    }

    private async void ConvertSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = FilesList.SelectedItems.Cast<FileItem>().ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Сначала выделите файлы в списке.");
            return;
        }

        await ConvertItemsAsync(selected);
    }

    private async Task ConvertItemsAsync(List<FileItem> items)
    {
        if (_isBusy || items.Count == 0) return;

        _isBusy = true;
        ConvertButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Progress.Value = 0;

        var results = new List<ConversionResult>();
        var completed = 0;

        try
        {
            foreach (var item in items)
            {
                item.Status = "Конвертация…";
                var result = await Task.Run(() => HeicConverter.Convert(item.Path));
                results.Add(result);

                item.Status = result.Success
                    ? $"Готово: {Path.GetFileName(result.OutputPath)}"
                    : $"Ошибка: {result.Error}";

                completed++;
                Progress.Value = (double)completed / items.Count;
            }

            var successful = results.Where(r => r.Success).ToList();
            var failed = results.Count - successful.Count;

            if (successful.Count > 0)
            {
                var answer = MessageBox.Show(this,
                    $"Успешно создано JPG: {successful.Count}.\nОшибок: {failed}.\n\nУдалить исходные HEIC-файлы для успешно преобразованных фотографий?",
                    "Конвертация завершена",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (answer == MessageBoxResult.Yes)
                {
                    var deleted = 0;
                    var deleteErrors = new List<string>();

                    foreach (var result in successful)
                    {
                        try
                        {
                            if (File.Exists(result.SourcePath))
                            {
                                File.Delete(result.SourcePath);
                                deleted++;
                            }
                        }
                        catch (Exception ex)
                        {
                            deleteErrors.Add($"{Path.GetFileName(result.SourcePath)}: {ex.Message}");
                        }
                    }

                    var summary = $"Удалено оригиналов: {deleted}.";
                    if (deleteErrors.Count > 0)
                        summary += "\nНе удалось удалить:\n" + string.Join("\n", deleteErrors.Take(5));

                    MessageBox.Show(this, summary, "Результат", MessageBoxButton.OK,
                        deleteErrors.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
            }
            else
            {
                MessageBox.Show(this, "Не удалось преобразовать файлы.\nПроверьте статусы в списке.",
                    "Ошибка конвертации", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            _isBusy = false;
            ConvertButton.IsEnabled = true;
            Progress.Visibility = Visibility.Collapsed;
            UpdateUi();
        }
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = FilesList.SelectedItems.Cast<FileItem>().ToList();
        foreach (var item in selected) Files.Remove(item);
        UpdateUi();
    }

    private void ClearList_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        Files.Clear();
        UpdateUi();
    }

    private void UpdateUi()
    {
        CountText.Text = $"{Files.Count} / {MaxFiles}";
        EmptyText.Visibility = Files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ConvertButton.IsEnabled = !_isBusy && Files.Count > 0;
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
            HideToTray();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowExit)
        {
            e.Cancel = true;
            HideToTray();
        }
        else
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        if (_isBusy)
        {
            MessageBox.Show(this, "Дождитесь завершения конвертации перед выходом.");
            return;
        }

        _allowExit = true;
        Close();
        Application.Current.Shutdown();
    }
}
