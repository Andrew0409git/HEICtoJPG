using System;
using System.Windows;
using Hardcodet.Wpf.TaskbarNotification;

namespace Heic2Jpg;

/// <summary>
/// Иконка в области уведомлений. Создаётся на старте приложения;
/// крестик окна прячет окно в трей, конвертация продолжается.
/// Двойной клик — открыть окно; ПКМ — меню «Открыть / Выход».
/// </summary>
public static class TrayIcon
{
    private static TaskbarIcon? _icon;
    private static bool _balloonShown;
    private static bool _available;

    /// <summary>true — иконка трея создана, окно можно прятать.</summary>
    public static bool Available => _available;

    /// <summary>Создаёт иконку трея (идемпотентно). Ошибки не бросает.</summary>
    public static void Create(Window window)
    {
        if (_icon != null) return;
        try
        {
            var iconSource = System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri("pack://application:,,,/app.ico", UriKind.RelativeOrAbsolute));
            _icon = new TaskbarIcon
            {
                ToolTipText = "HEIC → JPG — конвертер",
                IconSource = iconSource,
                ContextMenu = BuildMenu(window),
            };
            _icon.TrayMouseDoubleClick += (_, _) => ShowWindow(window);
            _available = true;
        }
        catch (Exception ex)
        {
            // без иконки трея прятать окно нельзя — окно останется закрываемым крестиком
            _icon = null;
            _available = false;
            Logger.Error("Не удалось создать иконку трея (продолжаем без трея)", ex);
        }
    }

    /// <summary>Сообщает (один раз за сессию), что окно спрятано в трей.</summary>
    public static void NotifyHidden()
    {
        if (!_available || _balloonShown) return;
        _balloonShown = true;
        try
        {
            _icon!.ShowBalloonTip("HEIC → JPG",
                "Приложение свернуто в область уведомлений. Двойной клик по иконке — открыть.",
                BalloonIcon.Info);
        }
        catch { /* балун не критичен */ }
    }

    private static System.Windows.Controls.ContextMenu BuildMenu(Window window)
    {
        var menu = new System.Windows.Controls.ContextMenu();
        var open = new System.Windows.Controls.MenuItem { Header = "Открыть" };
        open.Click += (_, _) => ShowWindow(window);
        var exit = new System.Windows.Controls.MenuItem { Header = "Выход" };
        exit.Click += (_, _) =>
        {
            if (window is MainWindow mw && mw.IsBusy)
            {
                var answer = MessageBox.Show(
                    "Идёт преобразование. Если выйти сейчас, оставшиеся файлы не будут обработаны.\nВсё равно выйти?",
                    "HEIC → JPG", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
                mw.CancelConversion();
            }
            _icon?.Dispose();
            _icon = null;
            _available = false;
            Application.Current.Shutdown();
        };
        menu.Items.Add(open);
        menu.Items.Add(exit);
        return menu;
    }

    private static void ShowWindow(Window window)
    {
        window.Show();
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Activate();
    }
}
