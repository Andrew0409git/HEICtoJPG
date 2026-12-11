using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Heic2Jpg;

/// <summary>JPEG-кодирование через WPF JpegBitmapEncoder.</summary>
public static class JpegCodec
{
    /// <summary>Кодирует RGB24 в JPEG в указанный поток. quality 1–100.</summary>
    public static bool Encode(Stream output, int width, int height, byte[] rgb24, int quality)
    {
        if (quality is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(quality));
        if (rgb24.Length < checked(width * height * 3))
            throw new ArgumentException("Буфер RGB24 меньше ожидаемого.");

        // libheif отдаёт RGB; WPF Bgr24 ждёт BGR — меняем местами R и B.
        for (int i = 0; i < rgb24.Length; i += 3)
            (rgb24[i], rgb24[i + 2]) = (rgb24[i + 2], rgb24[i]);

        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr24, null);
        bitmap.WritePixels(new System.Windows.Int32Rect(0, 0, width, height), rgb24, width * 3, 0);
        // Freeze: конвертация идёт в фоновом потоке — замороженный bitmap можно
        // передать в JpegBitmapEncoder из любого потока.
        bitmap.Freeze();

        var encoder = new JpegBitmapEncoder { QualityLevel = quality };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(output);
        return true;
    }
}
