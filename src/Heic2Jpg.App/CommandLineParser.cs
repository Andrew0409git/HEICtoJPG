using System;
using System.Collections.Generic;
using System.Linq;

namespace Heic2Jpg;

public enum LaunchMode
{
    /// <summary>Обычный запуск UI; файлы (если переданы) добавляются в список.</summary>
    UiWithFiles,
    /// <summary>ПКМ «Преобразовать в JPG»: тихо конвертировать и выйти.</summary>
    SilentConvert,
}

/// <summary>Разбор аргументов командной строки.</summary>
public sealed class CommandLineParser
{
    public LaunchMode Mode { get; }
    public List<string> FileList { get; } = new();

    public CommandLineParser(string[] args)
    {
        bool silent = false;
        foreach (string arg in args.Skip(1))
        {
            if (string.Equals(arg, "--convert", StringComparison.OrdinalIgnoreCase))
            {
                silent = true;
                continue;
            }
            FileList.Add(arg);
        }
        Mode = silent ? LaunchMode.SilentConvert : LaunchMode.UiWithFiles;
    }
}
