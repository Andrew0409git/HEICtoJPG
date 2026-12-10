using System.Windows;
using PhotoSauce.MagicScaler;
using PhotoSauce.NativeCodecs.Libheif;

namespace HeicToJpg;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Bundled libheif decoder avoids depending on Microsoft's optional HEIF codec.
        CodecManager.Configure(codecs => codecs.UseLibheif());
        base.OnStartup(e);
    }
}
