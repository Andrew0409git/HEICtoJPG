using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows;

namespace Heic2Jpg;

/// <summary>
/// Одиночный экземпляр: named mutex + named pipe (IPC).
/// Первый экземпляр владеет мьютексом и слушает pipe.
/// Второй отправляет пути через pipe и сразу выходит (файлы появятся в окне первого).
/// </summary>
public static class SingleInstance
{
    private const string MutexName = @"Local\Heic2Jpg.SingleInstance.3F5A9C21";
    private const string PipeName = "Heic2Jpg.IPC.3F5A9C21";

    private static Mutex? _mutex;

    public enum AcquireResult
    {
        /// <summary>Мы первый экземпляр — продолжаем работу.</summary>
        FirstInstance,
        /// <summary>Другой экземпляр получил файлы — нам нужно выйти.</summary>
        ForwardedAndExit,
        /// <summary>Мьютекс занят, но передать не удалось — выходим без UI.</summary>
        BusyExit,
    }

    public static AcquireResult Acquire(IReadOnlyList<string> files)
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool first);
        if (first)
        {
            StartPipeServer();
            return AcquireResult.FirstInstance;
        }
        // второй экземпляр: передаём файлы живому
        bool sent = TrySend(files);
        return sent ? AcquireResult.ForwardedAndExit : AcquireResult.BusyExit;
    }

    private static bool TrySend(IReadOnlyList<string> files)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            pipe.Connect(timeout: 2000);
            using var w = new StreamWriter(pipe, Encoding.UTF8) { AutoFlush = true };
            foreach (string f in files)
                w.WriteLine(f);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void StartPipeServer()
    {
        var thread = new Thread(ServerLoop)
        {
            IsBackground = true,
            Name = "Heic2Jpg.IPC.Server",
        };
        thread.Start();
    }

    private static void ServerLoop()
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In);
                server.WaitForConnection();
                var lines = new List<string>();
                using (var r = new StreamReader(server, Encoding.UTF8))
                {
                    string? line;
                    while ((line = r.ReadLine()) is not null)
                    {
                        if (line.Length > 0) lines.Add(line);
                    }
                }
                if (lines.Count > 0)
                    DeliverToUi(lines);
            }
            catch
            {
                // сервер живёт всю сессию; при сбое соединения просто продолжаем
            }
        }
    }

    private static void DeliverToUi(List<string> lines)
    {
        var app = System.Windows.Application.Current;
        if (app?.Dispatcher is { } d)
        {
            d.BeginInvoke(() =>
            {
                if (app.MainWindow is MainWindow w)
                {
                    w.EnqueueInitialFiles(lines);
                    w.Show();
                    if (w.WindowState == WindowState.Minimized)
                        w.WindowState = WindowState.Normal;
                    w.Activate();
                }
            });
        }
    }
}
