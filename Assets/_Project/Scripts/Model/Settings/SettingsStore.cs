using System;
using System.IO;
using MemoryPack;
using Microsoft.Extensions.Logging;

namespace XmasNostr.Model.Settings;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}

public sealed class SettingsStore(string path, ILogger<SettingsStore> logger) : ISettingsStore
{
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(path)) return MemoryPackSerializer.Deserialize<AppSettings>(File.ReadAllBytes(path)) ?? new();
        }
        catch (Exception e)
        {
            logger.SettingsLoadFailed(e.Message);
        }
        return new();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp"; // 書き込み途中で落ちても元の設定が残るようにする
            File.WriteAllBytes(temp, MemoryPackSerializer.Serialize(settings));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception e)
        {
            logger.SettingsSaveFailed(e.Message);
        }
    }
}
