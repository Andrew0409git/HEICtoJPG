using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace Heic2Jpg;

public partial class App : Application
{
    private const string ConvertMutexName = @"Local\Heic2Jpg.SilentConvert.3F5A9C21";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Logger.LogDirectoryOverride = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HEIC2JPG");

        // Глобальные обработчики ошибок: всё падает в error.log в профиле пользователя.
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException +=
            TaskScheduler_UnobservedTaskException;

        var parser = new CommandLineParser(Environment.GetCommandLineArgs());

        // 1) Режим ПКМ «Преобразовать в JPG»: тихая конвертация без окна.
        //    Поддерживаем и поддерживаем ПКМ-кнопку с путём к этому exe.
        if (parser.Mode == LaunchMode.SilentConvert && parser.FileList.Count > 0)
        {
            Logger.LogStartup("silent --convert");
            ContextMenuRegistration.Register(Environment.ProcessPath
                ?? Environment.GetCommandLineArgs()[0]);

            // Проводник при ПКМ по нескольким файлам запускает по процессу на файл —
            // сериализуем, чтобы не спорили за одни и те же подпапки JPG.
            using var convertMutex = new Mutex(initiallyOwned: false, ConvertMutexName);
            bool acquired = false;
            try
            {
                acquired = convertMutex.WaitOne(Timeout.Infinite);
            }
            catch { acquired = true; /* abandoned mutex — продолжаем */ }
            try
            {
                var worker = new SilentWorker(parser.FileList);
                int code = worker.Run();
                Shutdown(code);
            }
            finally
            {
                if (acquired) try { convertMutex.ReleaseMutex(); } catch { }
            }
            return;
        }

        // 2) UI-режим: только один экземпляр. Второй передаёт файлы первому.
        var acquire = SingleInstance.Acquire(parser.FileList);
        if (acquire != SingleInstance.AcquireResult.FirstInstance)
        {
            if (acquire == SingleInstance.AcquireResult.BusyExit)
                MessageBox.Show("Приложение «HEIC → JPG» уже запущено — оно в области уведомлений.",
                    "HEIC → JPG", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        // 3) Первый экземпляр: окно + трей + ПКМ-кнопка.
        Logger.LogStartup("ui");
        ContextMenuRegistration.Register(Environment.ProcessPath
            ?? Environment.GetCommandLineArgs()[0]);
        var window = new MainWindow();
        MainWindow = window;
        TrayIcon.Create(window); // создаём трей сразу; сбой не критичен
        if (parser.FileList.Count > 0)
            window.EnqueueInitialFiles(parser.FileList);
        window.Show();
    }

    private void App_DispatcherUnhandledException(object sender,
        System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        Logger.Error("Необработанная ошибка UI-потока", e.Exception);
        MessageBox.Show(e.Exception.Message, "HEIC → JPG — ошибка",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private void CurrentDomain_UnhandledException(object sender,
        UnhandledExceptionEventArgs e)
    {
        // Фоновый/не-UI поток упал. Пишем и падаем дальше — приложение
        // всё равно завершится; запись должна случиться до смерти процесса.
        if (e.ExceptionObject is Exception ex)
            Logger.Error("Необработанная ошибка (не-UI поток)", ex);
        else
            Logger.Error("Необработанная ошибка (не-UI поток): " + e.ExceptionObject);
    }

    private void TaskScheduler_UnobservedTaskException(object? sender,
        System.Threading.Tasks.UnobservedTaskExceptionEventArgs e)
    {
        // Задача-«сирота»: исключение никто не наблюдал — фиксируем и
        // отмечаем наблюдённым, чтобы не ронять процесс.
        Logger.Error("Необработанная ошибка фоновой задачи", e.Exception);
        e.SetObserved();
    }
}
