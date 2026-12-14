using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using LibHeifSharp;

namespace Heic2Jpg;

/// <summary>Формат ориентации EXIF (значения 1–8).</summary>
public enum ExifOrientation : byte
{
    Normal = 1,
    MirrorHorizontal = 2,
    Rotate180 = 3,
    MirrorVertical = 4,
    MirrorHorizontalAndRotate270 = 5,
    Rotate90 = 6,                     // повернуть на 90° по часовой
    MirrorHorizontalAndRotate90 = 7,
    Rotate270 = 8,                    // повернуть на 270° по часовой
}

/// <summary>Статус обработки одного файла.</summary>
public enum ItemStatus { Waiting, InProgress, Done, Failed, Cancelled }

/// <summary>Один элемент списка конвертации.</summary>
public sealed class ConversionItem
{
    public string SourcePath { get; }
    public string SourceDirectory { get; }
    public string TargetPath { get; }
    public string FileName { get; }
    public long SizeBytes { get; }
    public ItemStatus Status { get; set; } = ItemStatus.Waiting;
    public string StatusText { get; set; } = "Ожидание";
    public string? Error { get; set; }

    public ConversionItem(string sourcePath, string targetPath, long sizeBytes)
    {
        SourcePath = sourcePath;
        SourceDirectory = Path.GetDirectoryName(sourcePath) ?? "";
        TargetPath = targetPath;
        FileName = Path.GetFileName(sourcePath);
        SizeBytes = sizeBytes;
    }
}

/// <summary>Настройки конвертации.</summary>
public sealed class ConversionOptions
{
    /// <summary>Качество JPEG (1–100). По умолчанию 90.</summary>
    public int Quality { get; init; } = 90;
    /// <summary>Подпапка для результата ("JPG"); пустая строка = рядом с исходником.</summary>
    public string SubfolderName { get; init; } = "JPG";
    /// <summary>Удалять исходный HEIC после успешной конвертации (в Корзину).</summary>
    public bool DeleteSource { get; init; }
}

/// <summary>Итог конвертации серии файлов.</summary>
public sealed record ConversionSummary(int Total, int Succeeded, int Failed)
{
    public int Skipped => Total - Succeeded - Failed;
}

/// <summary>
/// Движок HEIC/HEIF → JPG. Декодирование — libheif (кодеки HEVC/AV1 внутри),
/// ориентация EXIF и irot/imir применяется libheif автоматически при декодировании,
/// JPEG-кодирование внедряется делегатом (WPF JpegBitmapEncoder в приложении).
/// </summary>
public sealed class HeicConverter
{
    /// <summary>Поддерживаемые расширения исходников.</summary>
    public static readonly string[] SourceExtensions = { ".heic", ".heif" };

    private readonly ConversionOptions _options;
    /// <summary>Кодировщик JPEG: (поток, ширина, высота, RGB24, качество).</summary>
    public static Func<Stream, int, int, byte[], int, bool> JpegEncodeImpl { get; set; }
        = static (_, _, _, _, _) => throw new PlatformNotSupportedException("JPEG-кодек не настроен.");

    public HeicConverter(ConversionOptions options) => _options = options;

    public static bool IsSupported(string path) =>
        SourceExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Целевой путь: подпапка JPG рядом с исходником; конфликты разрешаются суффиксом.</summary>
    public static string BuildTargetPath(string sourcePath, string subfolderName)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(sourcePath))!;
        string name = Path.GetFileNameWithoutExtension(sourcePath);
        string targetDir = string.IsNullOrEmpty(subfolderName) ? dir : Path.Combine(dir, subfolderName);
        return Path.Combine(targetDir, name + ".jpg");
    }

    /// <summary>
    /// Быстрая проверка по сигнатуре ISO-BMFF: бокс ftyp с major brand семейства HEIF/AVIF.
    /// </summary>
    public static bool LooksLikeHeic(Stream stream)
    {
        Span<byte> buf = stackalloc byte[12];
        int read = 0;
        while (read < 12)
        {
            int n = stream.Read(buf.Slice(read));
            if (n <= 0) break;
            read += n;
        }
        if (read < 12) return false;
        return buf[4] == (byte)'f' && buf[5] == (byte)'t' && buf[6] == (byte)'y' && buf[7] == (byte)'p'
            && buf[8] == (byte)'h'; // heic/heim/heis/heix/hevc/hevx/mif1…
    }

    /// <summary>Декодирует HEIC в плотный RGB24-буфер (без паддинга). Ориентация уже применена.</summary>
    public static (int Width, int Height, byte[] Rgb24) Decode(string path, CancellationToken ct)
    {
        using var ctx = new HeifContext(path);
        using var handle = ctx.GetPrimaryImageHandle();
        ct.ThrowIfCancellationRequested();
        using var image = handle.Decode(HeifColorspace.Rgb, HeifChroma.InterleavedRgb24);
        var plane = image.GetPlane(HeifChannel.Interleaved);
        int w = plane.Width, h = plane.Height, stride = plane.Stride;
        if (w <= 0 || h <= 0) throw new InvalidDataException($"Пустое изображение: {path}");
        var tight = new byte[w * h * 3];
        if (stride == w * 3)
        {
            Marshal.Copy(plane.Scan0, tight, 0, tight.Length);
        }
        else
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(plane.Scan0 + (nint)(y * stride), tight, y * w * 3, w * 3);
        }
        return (w, h, tight);
    }

    /// <summary>Конвертирует один файл. Исключение = ошибка конвертации.</summary>
    public ConversionItem ConvertOne(ConversionItem item, CancellationToken ct)
    {
        string source = item.SourcePath;
        string target = item.TargetPath;
        string? dir = Path.GetDirectoryName(target);
        if (dir == null) throw new InvalidOperationException("Не удалось определить целевую папку.");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(dir);

            var (w, h, rgb) = Decode(source, ct);
            ct.ThrowIfCancellationRequested();

            // Пишем во временный файл, затем атомарно перемещаем его.
            // Существующие JPG не перезаписываем: при конфликте добавляем суффикс.
            string requestedTarget = target;
            string tmp = requestedTarget + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JpegEncodeImpl(fs, w, h, rgb, _options.Quality);
                }
                // Do not publish a converted file after cancellation.
                ct.ThrowIfCancellationRequested();

                string baseName = Path.GetFileNameWithoutExtension(requestedTarget);
                string extension = Path.GetExtension(requestedTarget);
                for (int suffix = 0; ; suffix++)
                {
                    target = suffix == 0
                        ? requestedTarget
                        : Path.Combine(dir, $"{baseName} ({suffix}){extension}");
                    try
                    {
                        File.Move(tmp, target);
                        break;
                    }
                    catch (IOException) when (File.Exists(target))
                    {
                        // Файл уже существует (в том числе если другой процесс успел первым).
                    }
                }
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* очистка best-effort */ }
            }

            if (_options.DeleteSource)
            {
                // Keep the original if cancellation arrives after the JPG was committed.
                ct.ThrowIfCancellationRequested();
                NativeRecycleBin.SendToRecycleBin(source);
            }
            Logger.Info($"OK: \"{source}\" -> \"{target}\" ({w}x{h}, {rgb.Length / 1024} КБ вход, {sw.ElapsedMilliseconds} мс)");
            return item;
        }
        catch (Exception ex)
        {
            Logger.Error($"FAIL: \"{source}\"", ex);
            throw;
        }
    }
}
