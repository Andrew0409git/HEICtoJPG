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
        var parser = new CommandLineParser(Environment.GetCommandLineArgs());

        // 1) Режим ПКМ «Преобразовать в JPG»: тихая конвертация без окна.
        //    Поддерживаем и поддерживаем ПКМ-кнопку с путём к этому exe.
        if (parser.Mode == LaunchMode.SilentConvert && parser.FileList.Count > 0)
        {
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
        MessageBox.Show(e.Exception.Message, "HEIC → JPG — ошибка",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
