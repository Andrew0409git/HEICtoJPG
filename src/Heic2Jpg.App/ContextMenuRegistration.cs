using System;
using Microsoft.Win32;

namespace Heic2Jpg;

/// <summary>
/// Регистрация ПКМ-пункта «Преобразовать в JPG» для .heic/.heif в HKCU.
/// Вызывается приложением при каждом запуске с путём к текущему exe:
/// работает и для MSI-установки, и для portable-версии, и самовосстанавливается.
/// Через .NET Registry кириллица попадает в реестр как Unicode без ограничений MSI.
/// NSIS-установщик создаёт системные ключи HKLM; пользовательские HKCU нужны portable-версии.
/// </summary>
public static class ContextMenuRegistration
{
    private const string MenuLabel = "Преобразовать в JPG";

    public static void Register(string exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return;
        try
        {
            foreach (string ext in new[] { ".heic", ".heif" })
            {
                string baseKey = $@"Software\Classes\SystemFileAssociations\{ext}\shell\ConvertToJpg";
                using (var shell = Registry.CurrentUser.CreateSubKey(baseKey))
                {
                    shell.SetValue(null, MenuLabel);            // видимый текст пункта
                    shell.SetValue("Icon", $"\"{exePath}\"");     // иконка пункта
                }
                using var cmd = Registry.CurrentUser.CreateSubKey(baseKey + @"\command");
                cmd.SetValue(null, $"\"{exePath}\" --convert \"%1\"");
            }
        }
        catch (Exception ex)
        {
            // без права записи в реестр приложение всё равно работает
            Logger.Warn("Не удалось зарегистрировать пункт ПКМ (продолжаем без него): " + ex.Message);
        }
    }
}
