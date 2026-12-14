using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using LibHeifSharp;

namespace Heic2Jpg;

/// <summary>View-model строки списка: подпись на смену статуса.</summary>
public sealed class FileRow : INotifyPropertyChanged
{
    private string _statusText = "Ожидание";
    private ItemStatus _status = ItemStatus.Waiting;
    public ConversionItem Item { get; }
    public string FileName => Item.FileName;
    public string SourcePath => Item.SourcePath;
    public string SizeText { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public FileRow(ConversionItem item)
    {
        Item = item;
        double mb = item.SizeBytes / (1024.0 * 1024.0);
        SizeText = mb >= 1 ? $"{mb:F1} МБ" : $"{item.SizeBytes / 1024.0:F0} КБ";
    }

    public ItemStatus Status
    {
        get => _status;
        set { _status = value; Raise(nameof(Status)); Raise(nameof(StatusBrush)); }
    }

    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; Raise(nameof(StatusText)); }
    }

    public Brush StatusBrush => Status switch
    {
        ItemStatus.Done => new SolidColorBrush(Color.FromRgb(0x0F, 0x7B, 0x0F)),
        ItemStatus.Failed => new SolidColorBrush(Color.FromRgb(0xD1, 0x34, 0x38)),
        ItemStatus.InProgress => new SolidColorBrush(Color.FromRgb(0x00, 0x67, 0xC0)),
        ItemStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0x5F, 0x5F, 0x5F)),
        _ => new SolidColorBrush(Color.FromRgb(0x5F, 0x5F, 0x5F)),
    };

    private void Raise(string prop) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public partial class MainWindow : Window
{
    private readonly ObservableCollection<FileRow> _rows = new();
    private CancellationTokenSource? _cts;
    private bool _busy;
    private static readonly SolidColorBrush SuccessBrush = new(Color.FromRgb(0x0F, 0x7B, 0x0F));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(0xD1, 0x34, 0x38));

    public MainWindow()
    {
        InitializeComponent();
        FileList.ItemsSource = _rows;
        _rows.CollectionChanged += (_, _) => RefreshCounts();
        RefreshCounts();
        // JPEG-кодек WPF подключаем к Core
        HeicConverter.JpegEncodeImpl = JpegCodec.Encode;
        LanguageSelector.SelectedIndex = 0;
        ApplyLanguage("ru");
    }

    public bool IsBusy => _busy;

    /// <summary>Запрос на отмену текущей конвертации (для пункта «Выход» в трее).</summary>
    public void CancelConversion() => _cts?.Cancel();

    private string _language = "ru";
    private string T(string ru, string en) => _language == "en" ? en : ru;
    private void LanguageSelector_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || LanguageSelector.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        ApplyLanguage(item.Tag?.ToString() == "en" ? "en" : "ru");
    }
    private void ApplyLanguage(string language)
    {
        _language = language;
        TrayIcon.SetLanguage(language);
        LanguageLabel.Text = T("Язык", "Language");
        SubtitleText.Text = T("Перетащите файлы сюда или выберите вручную. Результат: подпапка JPG рядом с файлами.", "Drop files here or select them manually. Output: a JPG subfolder next to the originals.");
        DropTitleText.Text = T("Перетащите HEIC-файлы сюда", "Drop HEIC files here");
        DropHintText.Text = T("или нажмите, чтобы выбрать", "or click to browse");
        FileColumn.Header = T("Файл", "File"); SizeColumn.Header = T("Размер", "Size"); StatusColumn.Header = T("Статус", "Status");
        ClearButton.Content = T("Очистить список", "Clear list"); AddButton.Content = T("Выбрать файлы", "Add files");
        ConvertButton.Content = T("Преобразовать", "Convert"); CancelButton.Content = T("Отмена", "Cancel");
        foreach (var row in _rows) row.StatusText = row.Status switch { ItemStatus.Waiting => T("Ожидание", "Waiting"), ItemStatus.Done => T("Готово", "Done"), ItemStatus.Failed => T("Ошибка", "Error"), ItemStatus.InProgress => T("Преобразование…", "Converting…"), ItemStatus.Cancelled => T("Отменено", "Cancelled"), _ => row.StatusText };
    }

    // ---------- добавление файлов ----------
    private void AddFiles(string[] paths)
    {
        bool added = false;
        foreach (string raw in paths)
        {
            if (Directory.Exists(raw))
            {
                foreach (string f in Directory.EnumerateFiles(raw, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(HeicConverter.IsSupported))
                    added |= TryAdd(f);
            }
            else if (File.Exists(raw) && HeicConverter.IsSupported(raw))
            {
                added |= TryAdd(raw);
            }
        }
        if (added) RefreshCounts();
    }

    private bool TryAdd(string path)
    {
        string full = Path.GetFullPath(path);
        if (_rows.Any(r => string.Equals(r.SourcePath, full, StringComparison.OrdinalIgnoreCase)))
            return false;
        long size = 0;
        try { size = new FileInfo(full).Length; } catch { }
        var item = new ConversionItem(full, HeicConverter.BuildTargetPath(full, "JPG"), size);
        _rows.Add(new FileRow(item));
        return true;
    }

    public void EnqueueInitialFiles(IReadOnlyList<string> files)
    {
        AddFiles(files.ToArray());
        if (_rows.Count > 0)
        {
            ListArea.Visibility = Visibility.Visible;
            DropZone.Visibility = Visibility.Collapsed;
        }
    }

    private void RefreshCounts()
    {
        ConvertButton.IsEnabled = !_busy && _rows.Count > 0;
    }

    // ---------- drag & drop ----------
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        if (files) DropZone.Tag = "hover";
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        DropZone.Tag = null;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        DropZone.Tag = null;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            AddFiles(paths);
            if (_rows.Count > 0)
            {
                ListArea.Visibility = Visibility.Visible;
                DropZone.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void DropZone_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => OpenPicker();

    private void AddButton_Click(object sender, RoutedEventArgs e) => OpenPicker();

    private void OpenPicker()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = T("Выберите HEIC-файлы", "Select HEIC files"),
            Filter = T("HEIC-изображения (*.heic;*.heif)|*.heic;*.heif|Все файлы (*.*)|*.*", "HEIC images (*.heic;*.heif)|*.heic;*.heif|All files (*.*)|*.*"),
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) == true)
            AddFiles(dlg.FileNames);
        if (_rows.Count > 0)
        {
            ListArea.Visibility = Visibility.Visible;
            DropZone.Visibility = Visibility.Collapsed;
        }
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _rows.Clear();
        ListArea.Visibility = Visibility.Collapsed;
        DropZone.Visibility = Visibility.Visible;
    }

    // ---------- конвертация ----------
    private async void ConvertButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var pending = _rows.Where(r => r.Status is ItemStatus.Waiting or ItemStatus.Failed).ToList();
        if (pending.Count == 0)
        {
            MessageBox.Show(this, T("Нет файлов для преобразования.", "No files to convert."), "HEIC → JPG",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _busy = true;
        _cts = new CancellationTokenSource();
        SetUiBusy(true);
        ProgressArea.Visibility = Visibility.Visible;
        Progress.Value = 0;
        int done = 0, failed = 0;

        // Требования пользователя: качество 90, подпапка JPG, оригиналы удалять (в Корзину)
        var converter = new HeicConverter(new ConversionOptions
        {
            Quality = 90,
            SubfolderName = "JPG",
            DeleteSource = true,
        });
        try
        {
            foreach (var row in pending)
            {
                _cts.Token.ThrowIfCancellationRequested();
                row.Status = ItemStatus.InProgress;
                row.StatusText = T("Преобразование…", "Converting…");
                try
                {
                    await Task.Run(() => converter.ConvertOne(row.Item, _cts.Token), _cts.Token);
                    row.Status = ItemStatus.Done;
                    row.StatusText = T("Готово", "Done");
                    done++;
                }
                catch (OperationCanceledException)
                {
                    row.Status = ItemStatus.Cancelled;
                    row.StatusText = T("Отменено", "Cancelled");
                    throw;
                }
                catch (Exception ex)
                {
                    row.Status = ItemStatus.Failed;
                    row.StatusText = T("Ошибка", "Error");
                    row.Item.Error = ex.Message;
                    // Основной FAIL уже записан в ConvertOne; здесь — деталь UI-цикла.
                    Logger.Error($"Ошибка в UI-списке: \"{row.SourcePath}\"", ex);
                    failed++;
                }
                Progress.Value = (done + failed) * 100.0 / pending.Count;
                ProgressText.Text = $"{done + failed} / {pending.Count}";
            }
        }
        catch (OperationCanceledException)
        {
            // отмена: помечаем оставшиеся
            foreach (var row in pending.Where(r => r.Status == ItemStatus.Waiting || r.Status == ItemStatus.InProgress))
            {
                row.Status = ItemStatus.Cancelled;
                row.StatusText = T("Отменено", "Cancelled");
            }
        }
        finally
        {
            _busy = false;
            _cts.Dispose();
            _cts = null;
            SetUiBusy(false);
        }

        // итог
        Activate(); // окно могло быть спрятано в трей
        string message = failed == 0
            ? T($"Готово: {done} из {pending.Count} файлов. Папка «JPG» рядом с исходниками.", $"Done: {done} of {pending.Count} files. Output is in the JPG subfolder.")
            : T($"Готово: {done}, ошибок: {failed}. Подробности — в статусах списка.", $"Done: {done}, errors: {failed}. See file statuses for details.");
        MessageBox.Show(this, message, "HEIC → JPG", MessageBoxButton.OK,
            failed == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);

        // удаляем успешно обработанные строки из списка
        foreach (var row in _rows.Where(r => r.Status == ItemStatus.Done).ToList())
            _rows.Remove(row);
        if (_rows.Count == 0)
        {
            ListArea.Visibility = Visibility.Collapsed;
            DropZone.Visibility = Visibility.Visible;
            ProgressArea.Visibility = Visibility.Collapsed;
        }
        RefreshCounts();
    }

    private void SetUiBusy(bool busy)
    {
        ConvertButton.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        AddButton.IsEnabled = !busy;
        ClearButton.IsEnabled = !busy;
        RefreshCounts();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
        => _cts?.Cancel();

    // ---------- трей и закрытие ----------
    private void Window_Closing(object sender, CancelEventArgs e)
    {
        // Крестик сворачивает в трей (конвертация продолжается).
        // Если иконка трея не создалась — закрываем приложение обычным образом.
        if (TrayIcon.Available)
        {
            e.Cancel = true;
            Hide();
            TrayIcon.NotifyHidden();
        }
        else
        {
            Application.Current.Shutdown();
        }
    }
}
