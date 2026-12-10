using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.IO;

namespace HeicToJpg.Models;

public sealed class FileItem : INotifyPropertyChanged
{
    private string _status = "Готов к конвертации";

    public FileItem(string path)
    {
        Path = path;
        Name = System.IO.Path.GetFileName(path);
    }

    public string Path { get; }
    public string Name { get; }

    public string Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
