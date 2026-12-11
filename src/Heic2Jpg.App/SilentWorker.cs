using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Heic2Jpg;

/// <summary>
/// Режим ПКМ «Преобразовать в JPG»: без UI, конвертирует и выходит.
/// Ошибки отдельных файлов не прерывают пакет; итог — в коде возврата.
/// </summary>
public sealed class SilentWorker
{
    private readonly IReadOnlyList<string> _files;

    public SilentWorker(IReadOnlyList<string> files) => _files = files;

    public int Run()
    {
        HeicConverter.JpegEncodeImpl = JpegCodec.Encode;
        Logger.LogStartup("silent --convert");

        int ok = 0, fail = 0;
        // Требования пользователя: качество 90, подпапка JPG, оригиналы удалять (в Корзину)
        var converter = new HeicConverter(new ConversionOptions
        {
            Quality = 90,
            SubfolderName = "JPG",
            DeleteSource = true,
        });
        Logger.Info($"тихий режим: файлов { _files.Count }: {string.Join(" | ", _files)}");
        foreach (string raw in _files)
        {
            string path = raw;
            if (!File.Exists(path)) { fail++; Logger.Warn($"файл не найден: \"{path}\""); continue; }
            if (!HeicConverter.IsSupported(path)) { fail++; Logger.Warn($"не HEIC: \"{path}\""); continue; }
            try
            {
                var item = new ConversionItem(Path.GetFullPath(path),
                    HeicConverter.BuildTargetPath(path, "JPG"), new FileInfo(path).Length);
                converter.ConvertOne(item, CancellationToken.None);
                ok++;
            }
            catch
            {
                fail++;
            }
        }
        Logger.Info($"тихий режим завершён: OK {ok}, ошибок {fail}");
        return fail == 0 ? 0 : (ok > 0 ? 2 : 1);
    }
}
