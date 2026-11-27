using Reloaded.Mod.Interfaces;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace p3rpc.rpc.Template.Configuration;

public class Configurable<TParentType> : IUpdatableConfigurable
    where TParentType : Configurable<TParentType>, new()
{
    public static JsonSerializerOptions SerializerOptions { get; } = new()
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true
    };

    [Browsable(false)]
    public event Action<IUpdatableConfigurable>? ConfigurationUpdated;

    [JsonIgnore]
    [Browsable(false)]
    public string? FilePath { get; private set; }

    [JsonIgnore]
    [Browsable(false)]
    public string? ConfigName { get; private set; }

    [JsonIgnore]
    [Browsable(false)]
    private FileSystemWatcher? ConfigWatcher { get; set; }

    [JsonIgnore]
    [Browsable(false)]
    public Action? Save { get; private set; }

    [Browsable(false)]
    private static readonly object ReadLock = new();

    [Browsable(false)]
    private bool _disposed;

    private void Initialize(string filePath, string configName)
    {
        FilePath = filePath;
        ConfigName = configName;
        MakeConfigWatcher();
        Save = OnSave;
    }

    public void DisposeEvents()
    {
        _disposed = true;
        ConfigWatcher?.Dispose();
        ConfigWatcher = null;
        ConfigurationUpdated = null;
    }

    public static TParentType FromFile(string filePath, string configName) => ReadFrom(filePath, configName);

    private void MakeConfigWatcher()
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        ConfigWatcher = new FileSystemWatcher(directory, Path.GetFileName(FilePath)!);
        ConfigWatcher.Changed += (_, _) => OnConfigurationUpdated();
        ConfigWatcher.EnableRaisingEvents = true;
    }

    private void OnConfigurationUpdated()
    {
        lock (ReadLock)
        {
            // FileSystemWatcher.Changed routinely fires twice per save; ignore duplicate events after disposal
            // so we never overwrite the new instance's ConfigurationUpdated handler with null.
            if (_disposed)
                return;

            try
            {
                var newConfig = Utilities.TryGetValue(() => ReadFrom(FilePath!, ConfigName!), 1000, 10);
                var subscribers = ConfigurationUpdated;
                newConfig.ConfigurationUpdated = subscribers;
                DisposeEvents();
                subscribers?.Invoke(newConfig);
            }
            catch
            {
                // Never let a transient file-lock or malformed edit crash P3R.exe on a ThreadPool thread.
            }
        }
    }

    private void OnSave()
    {
        var parent = (TParentType)this;
        File.WriteAllText(FilePath!, JsonSerializer.Serialize(parent, SerializerOptions));
    }

    private static TParentType ReadFrom(string filePath, string configName)
    {
        TParentType? result = null;
        if (File.Exists(filePath))
        {
            try
            {
                result = JsonSerializer.Deserialize<TParentType>(File.ReadAllBytes(filePath), SerializerOptions);
            }
            catch
            {
                result = null;
            }
        }

        result ??= new TParentType();
        result.Initialize(filePath, configName);
        return result;
    }
}
