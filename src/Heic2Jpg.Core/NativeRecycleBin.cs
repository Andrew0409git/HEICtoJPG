using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Heic2Jpg;

/// <summary>
/// Удаление файлов в Корзину Windows через SHFileOperation (FO_DELETE | FOF_ALLOWUNDO).
/// На non-Windows деградирует до обычного File.Delete (только для тестов).
/// </summary>
public static class NativeRecycleBin
{
    /// <summary>Хук для подмены в тестах; null = использовать SHFileOperation.</summary>
    public static Action<string>? RecycleImpl { get; set; }

    public static void SendToRecycleBin(string path)
    {
        if (RecycleImpl != null)
        {
            RecycleImpl(path);
            return;
        }
        if (!OperatingSystem.IsWindows())
        {
            File.Delete(path);
            return;
        }
        ToRecycleBinWindows(path);
    }

    // --- SHFileOperation (shell32) -------------------------------------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCTW
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    private const uint FO_DELETE = 3;
    private const ushort FOF_ALLOWUNDO = 0x40;
    private const ushort FOF_NOCONFIRMATION = 0x10;
    private const ushort FOF_SILENT = 0x4;
    private const ushort FOF_NOERRORUI = 0x400;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCTW op);

    private static void ToRecycleBinWindows(string path)
    {
        var op = new SHFILEOPSTRUCTW
        {
            hwnd = IntPtr.Zero,
            wFunc = FO_DELETE,
            pFrom = path + "\0\0", // двойной NUL-терминатор обязателен
            fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI),
        };
        int rc = SHFileOperation(ref op);
        if (rc != 0 || op.fAnyOperationsAborted != 0)
            throw new IOException($"Не удалось переместить файл в Корзину (код {rc}, отменено: {op.fAnyOperationsAborted != 0}): {path}");
    }
}
