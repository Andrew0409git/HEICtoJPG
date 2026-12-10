using System.IO;
using PhotoSauce.MagicScaler;

namespace HeicToJpg.Services;

public sealed record ConversionResult(string SourcePath, string? OutputPath, string? Error)
{
    public bool Success => OutputPath is not null && Error is null;
}

public static class HeicConverter
{
    public static ConversionResult Convert(string sourcePath)
    {
        string? tempPath = null;

        try
        {
            var sourceDirectory = Path.GetDirectoryName(sourcePath)
                ?? throw new InvalidOperationException("Не удалось определить папку исходного файла.");

            var outputDirectory = Path.Combine(sourceDirectory, "JPG");
            Directory.CreateDirectory(outputDirectory);

            var baseName = Path.GetFileNameWithoutExtension(sourcePath);
            var outputPath = GetUniquePath(outputDirectory, baseName, ".jpg");
            tempPath = GetUniquePath(outputDirectory, baseName + ".__working", ".jpg");

            var settings = new ProcessImageSettings
            {
                EncoderOptions = new JpegEncoderOptions(94, ChromaSubsampleMode.Default, false)
            };
            settings.TrySetEncoderFormat(ImageMimeTypes.Jpeg);

            MagicImageProcessor.ProcessImage(sourcePath, tempPath, settings);

            // Basic integrity check before publishing the JPG or allowing source deletion.
            var info = new FileInfo(tempPath);
            if (!info.Exists || info.Length < 4)
                throw new InvalidDataException("Созданный JPG пуст или повреждён.");

            using (var stream = File.OpenRead(tempPath))
            {
                Span<byte> signature = stackalloc byte[3];
                if (stream.Read(signature) != 3 ||
                    signature[0] != 0xFF || signature[1] != 0xD8 || signature[2] != 0xFF)
                    throw new InvalidDataException("Файл не прошёл проверку JPEG.");
            }

            // Move without overwrite. If a collision appears meanwhile, choose another name.
            while (true)
            {
                try
                {
                    File.Move(tempPath, outputPath);
                    tempPath = null;
                    break;
                }
                catch (IOException) when (File.Exists(outputPath))
                {
                    outputPath = GetUniquePath(outputDirectory, baseName, ".jpg");
                }
            }

            return new ConversionResult(sourcePath, outputPath, null);
        }
        catch (Exception ex)
        {
            return new ConversionResult(sourcePath, null, ex.Message);
        }
        finally
        {
            if (tempPath is not null)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                catch { /* Leave cleanup for a later run; never hide the conversion error. */ }
            }
        }
    }

    private static string GetUniquePath(string directory, string name, string extension)
    {
        var candidate = Path.Combine(directory, name + extension);
        var index = 2;

        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{name}_{index}{extension}");
            index++;
        }

        return candidate;
    }
}
