using System;
using System.IO;
using System.Text;
using Heic2Jpg;
using Xunit;

namespace Heic2Jpg.Tests;

public class ExifParserTests
{
    // Строим минимальные EXIF-байты с заданной ориентацией.
    private static byte[] MakeExif(ushort orientation, bool littleEndian = true, bool withExifPrefix = false)
    {
        var tiff = new MemoryStream();
        byte bm = littleEndian ? (byte)'I' : (byte)'M';
        tiff.Write(new byte[] { bm, bm, 0x2A, 0x00 });     // «II» + 42 (LE) — для BE переставим ниже
        tiff.Write(new byte[] { 0x08, 0x00, 0x00, 0x00 }); // IFD0 offset = 8
        tiff.Write(new byte[] { 0x01, 0x00 });             // 1 запись
        // запись Orientation: tag=0x0112 type=3 count=1 value=<orientation>
        tiff.Write(new byte[] { 0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00 });
        tiff.Write(new byte[] { (byte)(orientation & 0xFF), (byte)(orientation >> 8), 0x00, 0x00 });
        tiff.Write(new byte[] { 0x00, 0x00, 0x00, 0x00 }); // next IFD = 0
        byte[] tiffBytes = tiff.ToArray();
        if (!littleEndian)
        {
            // пересобрать как big-endian
            var be = new byte[tiffBytes.Length];
            Array.Copy(tiffBytes, be, be.Length);
            be[2] = 0x00; be[3] = 0x2A;                    // 42 BE
            be[4] = 0x00; be[5] = 0x00; be[6] = 0x00; be[7] = 0x08;
            be[8] = 0x00; be[9] = 0x01;                    // count=1 BE
            be[10] = 0x01; be[11] = 0x12;                  // tag BE
            be[12] = 0x00; be[13] = 0x03;
            be[14] = 0x00; be[15] = 0x01;
            be[16] = 0x00; be[17] = 0x00; be[18] = 0x00; be[19] = 0x01;
            be[20] = 0x00; be[21] = (byte)(orientation >> 8); be[22] = (byte)(orientation & 0xFF); be[23] = 0x00;
            tiffBytes = be;
        }

        if (withExifPrefix)
        {
            var withPrefix = new byte[6 + tiffBytes.Length];
            "Exif\0\0"u8.ToArray().CopyTo(withPrefix, 0);
            tiffBytes.CopyTo(withPrefix, 6);
            return withPrefix;
        }
        return tiffBytes;
    }

    [Theory]
    [InlineData(1, ExifOrientation.Normal)]
    [InlineData(2, ExifOrientation.MirrorHorizontal)]
    [InlineData(3, ExifOrientation.Rotate180)]
    [InlineData(4, ExifOrientation.MirrorVertical)]
    [InlineData(5, ExifOrientation.MirrorHorizontalAndRotate270)]
    [InlineData(6, ExifOrientation.Rotate90)]
    [InlineData(7, ExifOrientation.MirrorHorizontalAndRotate90)]
    [InlineData(8, ExifOrientation.Rotate270)]
    public void ParsesAllOrientations_LittleEndian(int raw, ExifOrientation expected)
    {
        var exif = MakeExif((ushort)raw);
        Assert.Equal(expected, ExifParser.GetOrientation(exif));
    }

    [Fact]
    public void ParsesBigEndian()
    {
        // «MM» + 42 BE + IFD0@8 + 1 запись: tag 0x0112 BE, type 3, count 1, value 6
        var be = new byte[]
        {
            (byte)'M', (byte)'M', 0x00, 0x2A,   0x00, 0x00, 0x00, 0x08,
            0x00, 0x01,                            // 1 запись
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01,   // Orientation SHORT
            0x00, 0x06, 0x00, 0x00,                // value = 6
            0x00, 0x00, 0x00, 0x00
        };
        Assert.Equal(ExifOrientation.Rotate90, ExifParser.GetOrientation(be));
    }

    [Fact]
    public void ParsesWithExifPrefix()
    {
        var exif = MakeExif(6, withExifPrefix: true);
        Assert.Equal(ExifOrientation.Rotate90, ExifParser.GetOrientation(exif));
    }

    [Fact]
    public void EmptyAndGarbageReturnNormal()
    {
        Assert.Equal(ExifOrientation.Normal, ExifParser.GetOrientation(Array.Empty<byte>()));
        Assert.Equal(ExifOrientation.Normal, ExifParser.GetOrientation(new byte[] { 1, 2, 3 }));
        Assert.Equal(ExifOrientation.Normal,
            ExifParser.GetOrientation(new byte[50])); // нули — нет «II»/«MM»
    }

    [Fact]
    public void InvalidValueClampsToNormal()
    {
        var exif = MakeExif(99);
        Assert.Equal(ExifOrientation.Normal, ExifParser.GetOrientation(exif));
    }
}

public class PathPlanningTests
{
    [Fact]
    public void BuildsSubfolderTarget()
    {
        // Проверяем семантику, а не разделители: подпапка JPG рядом с исходником.
        string src = Path.Combine("C:", "Photos", "IMG_1234.heic");
        string target = HeicConverter.BuildTargetPath(src, "JPG");
        Assert.EndsWith(Path.Combine("Photos", "JPG", "IMG_1234.jpg"), target);
        Assert.DoesNotContain("IMG_1234.heic", target);
    }

    [Fact]
    public void EmptySubfolderMeansSameDirectory()
    {
        // Абсолютный путь (иначе Path.GetFullPath на Linux склеит его с cwd)
        string src = Path.Combine(Path.GetTempPath(), "P", "img.heic");
        string target = HeicConverter.BuildTargetPath(src, "");
        Assert.EndsWith(Path.Combine("P", "img.jpg"), target);
        Assert.Equal(Path.GetDirectoryName(Path.GetFullPath(src)), Path.GetDirectoryName(target));
    }

    [Fact]
    public void IsSupportedExtensions()
    {
        Assert.True(HeicConverter.IsSupported("a.HEIC"));
        Assert.True(HeicConverter.IsSupported("b.heic"));
        Assert.True(HeicConverter.IsSupported("c.heif"));
        Assert.False(HeicConverter.IsSupported("d.jpg"));
        Assert.False(HeicConverter.IsSupported("e.png"));
    }

    [Fact]
    public void LooksLikeHeicDetectsFtyp()
    {
        byte[] good = new byte[12];
        "....ftypheic"u8.ToArray().CopyTo(good, 0);
        using var ms = new MemoryStream(good);
        Assert.True(HeicConverter.LooksLikeHeic(ms));

        byte[] bad = Encoding.UTF8.GetBytes("not a heic");
        using var ms2 = new MemoryStream(bad);
        Assert.False(HeicConverter.LooksLikeHeic(ms2));
    }
}

public class ConversionEngineTests
{
    private static string Fixtures { get; } = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures"));

    [Fact]
    public void DecodeReturnsRgbAndAppliesOrientation()
    {
        string src = Path.Combine(Fixtures, "quad_orient6.heic");
        var (w, h, rgb) = HeicConverter.Decode(src, default);
        // ориентация 6 = 90°CW: сохранено 320x240 → вывод 240x320
        Assert.Equal(240, w);
        Assert.Equal(320, h);
        Assert.Equal(w * h * 3, rgb.Length);
    }

    [Fact]
    public void DecodeNoExifKeepsSize()
    {
        var (w, h, _) = HeicConverter.Decode(Path.Combine(Fixtures, "quad_noexif.heic"), default);
        Assert.Equal(320, w);
        Assert.Equal(240, h);
    }

    [Fact]
    public void CorruptFileThrowsHeifException()
    {
        string src = Path.Combine(Fixtures, "corrupt.heic");
        Assert.ThrowsAny<Exception>(() => HeicConverter.Decode(src, default));
    }

    [Fact]
    public void ConvertOneWritesJpgToSubfolder()
    {
        // копируем фикстуру во временную папку (Core пишет рядом с файлом)
        string dir = Path.Combine(Path.GetTempPath(), "h2j_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "photo.heic");
        File.Copy(Path.Combine(Fixtures, "quad_noexif.heic"), src);

        try
        {
            var conv = new HeicConverter(new ConversionOptions { Quality = 90 });
            var item = new ConversionItem(src, HeicConverter.BuildTargetPath(src, "JPG"),
                new FileInfo(src).Length);
            // stub-кодировщик: пишет заголовок JPEG (FFD8) + пиксели
            HeicConverter.JpegEncodeImpl = (stream, w, h, rgb, q) =>
            {
                stream.Write(new byte[] { 0xFF, 0xD8, 0xFF });
                stream.Write(rgb, 0, 32);
                stream.Write(new byte[] { 0xFF, 0xD9 });
                return true;
            };
            conv.ConvertOne(item, default);

            string target = Path.Combine(dir, "JPG", "photo.jpg");
            Assert.True(File.Exists(target), "JPG не создан");
            byte[] head = new byte[2];
            using (var fs = File.OpenRead(target)) fs.ReadExactly(head);
            Assert.Equal(0xFF, head[0]);
            Assert.Equal(0xD8, head[1]);
        }
        finally
        {
            HeicConverter.JpegEncodeImpl = null!;
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ConvertOneDoesNotOverwriteExistingJpg()
    {
        string dir = Path.Combine(Path.GetTempPath(), "h2j_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "photo.heic");
        File.Copy(Path.Combine(Fixtures, "quad_noexif.heic"), src);
        string outputDir = Path.Combine(dir, "JPG");
        Directory.CreateDirectory(outputDir);
        string existing = Path.Combine(outputDir, "photo.jpg");
        byte[] originalBytes = { 1, 2, 3, 4 };
        File.WriteAllBytes(existing, originalBytes);

        try
        {
            var conv = new HeicConverter(new ConversionOptions { Quality = 90 });
            var item = new ConversionItem(src, HeicConverter.BuildTargetPath(src, "JPG"),
                new FileInfo(src).Length);
            HeicConverter.JpegEncodeImpl = (stream, w, h, rgb, q) =>
            {
                stream.Write(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });
                return true;
            };
            conv.ConvertOne(item, default);

            Assert.Equal(originalBytes, File.ReadAllBytes(existing));
            Assert.True(File.Exists(Path.Combine(outputDir, "photo (1).jpg")));
        }
        finally
        {
            HeicConverter.JpegEncodeImpl = null!;
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ConvertOneDeletesSourceWhenOptionSet()
    {
        string dir = Path.Combine(Path.GetTempPath(), "h2j_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "del.heic");
        File.Copy(Path.Combine(Fixtures, "quad_noexif.heic"), src);
        string recycledTo = "";
        NativeRecycleBin.RecycleImpl = p => { recycledTo = p; File.Delete(p); };

        try
        {
            var conv = new HeicConverter(new ConversionOptions { Quality = 90, DeleteSource = true });
            var item = new ConversionItem(src, HeicConverter.BuildTargetPath(src, "JPG"),
                new FileInfo(src).Length);
            HeicConverter.JpegEncodeImpl = (stream, w, h, rgb, q) => { stream.WriteByte(0xFF); return true; };
            conv.ConvertOne(item, default);

            Assert.Equal(src, recycledTo);
            Assert.False(File.Exists(src));
            Assert.True(File.Exists(Path.Combine(dir, "JPG", "del.jpg")));
        }
        finally
        {
            NativeRecycleBin.RecycleImpl = null;
            HeicConverter.JpegEncodeImpl = null!;
            Directory.Delete(dir, recursive: true);
        }
    }
    [Fact]
    public void ConvertOneHonorsCancellationAndKeepsSource()
    {
        string dir = Path.Combine(Path.GetTempPath(), "h2j_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string src = Path.Combine(dir, "cancel.heic");
        File.Copy(Path.Combine(Fixtures, "quad_noexif.heic"), src);
        bool recycleCalled = false;

        try
        {
            using var cts = new System.Threading.CancellationTokenSource();
            var conv = new HeicConverter(new ConversionOptions { Quality = 90, DeleteSource = true });
            var item = new ConversionItem(src, HeicConverter.BuildTargetPath(src, "JPG"),
                new FileInfo(src).Length);
            NativeRecycleBin.RecycleImpl = _ => recycleCalled = true;
            HeicConverter.JpegEncodeImpl = (stream, w, h, rgb, q) =>
            {
                stream.Write(new byte[] { 0xFF, 0xD8, 0xFF });
                cts.Cancel();
                return true;
            };

            Assert.Throws<System.OperationCanceledException>(() => conv.ConvertOne(item, cts.Token));
            Assert.True(File.Exists(src), "Исходник должен остаться на месте");
            Assert.False(File.Exists(Path.Combine(dir, "JPG", "cancel.jpg")), "Отменённый JPG не должен попасть в результат");
            Assert.Empty(Directory.GetFiles(Path.Combine(dir, "JPG")));
            Assert.False(recycleCalled, "Исходник нельзя отправлять в Корзину после отмены");
        }
        finally
        {
            NativeRecycleBin.RecycleImpl = null;
            HeicConverter.JpegEncodeImpl = null!;
            Directory.Delete(dir, recursive: true);
        }
    }

}

public class LoggerTests
{
    private static string NewDir() =>
        Path.Combine(Path.GetTempPath(), "h2j_tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void WritesLogIntoConfiguredDirectory()
    {
        string dir = NewDir();
        try
        {
            Logger.LogDirectoryOverride = dir;
            Logger.ResetPathCache();
            Logger.Info("тест-сообщение 123");
            string log = Path.Combine(dir, "error.log");
            Assert.True(File.Exists(log), "error.log не создан");
            string text = File.ReadAllText(log);
            Assert.Contains("[INFO ]", text);
            Assert.Contains("тест-сообщение 123", text);
            Assert.StartsWith("20", text.TrimStart()); // метка времени yyyy-…
        }
        finally
        {
            Logger.LogDirectoryOverride = null;
            Logger.ResetPathCache();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ErrorLogsExceptionTypeMessageAndStack()
    {
        string dir = NewDir();
        try
        {
            Logger.LogDirectoryOverride = dir;
            Logger.ResetPathCache();
            Logger.Error("падение", new InvalidDataException("битый файл"));
            string text = File.ReadAllText(Path.Combine(dir, "error.log"));
            Assert.Contains("[ERROR]", text);
            Assert.Contains("InvalidDataException", text);
            Assert.Contains("битый файл", text);
        }
        finally
        {
            Logger.LogDirectoryOverride = null;
            Logger.ResetPathCache();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TwoLinesInSequenceAppendToSameFile()
    {
        string dir = NewDir();
        try
        {
            Logger.LogDirectoryOverride = dir;
            Logger.ResetPathCache();
            Logger.Info("первая");
            Logger.Info("вторая");
            string[] lines = File.ReadAllLines(Path.Combine(dir, "error.log"));
            Assert.True(lines.Length >= 2, "строк меньше 2");
            Assert.Contains("первая", lines[0]);
            Assert.Contains("вторая", lines[^1]);
        }
        finally
        {
            Logger.LogDirectoryOverride = null;
            Logger.ResetPathCache();
            Directory.Delete(dir, recursive: true);
        }
    }
}
