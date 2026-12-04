using System.Text.Json;
using Microsoft.Win32;

namespace HasaLab.Guard;

/// <summary>One registry DWORD a lockdown sets. <see cref="Key"/> is a full path such as <c>HKEY_USERS\S-1-5-…\Software\…</c>.</summary>
public sealed record PolicyValue(string Key, string Name, int Value);

/// <summary>§9.1 layers 3 and 7: the registry values a lockdown sets for the signed-in student.</summary>
public static class PolicyKeys
{
    public const string UsbStorKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\USBSTOR";

    public static IReadOnlyList<PolicyValue> For(string userSid, GuardPolicy policy)
    {
        var user = $@"HKEY_USERS\{userSid}\Software\Microsoft\Windows\CurrentVersion\Policies";
        List<PolicyValue> values =
        [
            new($@"{user}\System", "DisableTaskMgr", 1),
            new($@"{user}\System", "DisableLockWorkstation", 1),
            new($@"{user}\System", "DisableChangePassword", 1),
            new($@"{user}\Explorer", "NoLogoff", 1),
            new($@"{user}\Explorer", "NoClose", 1),
        ];
        if (policy.BlockUsbStorage) values.Add(new(UsbStorKey, "Start", 4));
        return values;
    }

    private static readonly System.Text.RegularExpressions.Regex UserPolicyKey = new(
        @"^HKEY_USERS\\S-1-5-21(-\d+){4}\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\(System|Explorer)$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly HashSet<string> SystemNames = new(StringComparer.OrdinalIgnoreCase) { "DisableTaskMgr", "DisableLockWorkstation", "DisableChangePassword" };
    private static readonly HashSet<string> ExplorerNames = new(StringComparer.OrdinalIgnoreCase) { "NoLogoff", "NoClose" };

    /// <summary>
    /// Only the values <see cref="For"/> can produce, with values they can sensibly have: a journal entry (written to
    /// disk, read back by a service running as SYSTEM) for any other key, name or value is ignored.
    /// </summary>
    public static bool IsKnown(string key, string name, int? value)
    {
        if (key.Equals(UsbStorKey, StringComparison.OrdinalIgnoreCase))
            return name.Equals("Start", StringComparison.OrdinalIgnoreCase) && value is null or 3 or 4;
        var match = UserPolicyKey.Match(key);
        if (!match.Success || value is not (null or 0 or 1)) return false;
        return match.Groups[2].Value.Equals("System", StringComparison.OrdinalIgnoreCase) ? SystemNames.Contains(name) : ExplorerNames.Contains(name);
    }
}

/// <summary>The registry, so tests can use a fake or a sandbox key. Values are DWORDs; null means "not set".</summary>
public interface IRegistryAccess
{
    /// <summary>Whether the key's hive is loaded (a user's hive is only there while they're signed in).</summary>
    bool HiveAvailable(string key);

    int? Get(string key, string name);
    void Set(string key, string name, int value);
    void Delete(string key, string name);
}

/// <summary>The real registry (HKEY_USERS and HKEY_LOCAL_MACHINE).</summary>
public sealed class WindowsRegistry : IRegistryAccess
{
    public bool HiveAvailable(string key)
    {
        var (root, path) = Split(key);
        if (root != Registry.Users) return true;
        var sid = path.Split('\\')[0];
        using var hive = root.OpenSubKey(sid);
        return hive is not null;
    }

    public int? Get(string key, string name)
    {
        var (root, path) = Split(key);
        using var k = root.OpenSubKey(path);
        return k?.GetValue(name) is int value ? value : null;
    }

    public void Set(string key, string name, int value)
    {
        var (root, path) = Split(key);
        using var k = root.CreateSubKey(path, writable: true);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }

    public void Delete(string key, string name)
    {
        var (root, path) = Split(key);
        using var k = root.OpenSubKey(path, writable: true);
        k?.DeleteValue(name, throwOnMissingValue: false);
    }

    private static (RegistryKey Root, string Path) Split(string key)
    {
        var slash = key.IndexOf('\\');
        var hive = slash < 0 ? key : key[..slash];
        var path = slash < 0 ? "" : key[(slash + 1)..];
        var root = hive switch
        {
            "HKEY_USERS" => Registry.Users,
            "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKEY_CURRENT_USER" => Registry.CurrentUser,   // tests only
            _ => throw new ArgumentException($"Unsupported registry hive in {key}"),
        };
        return (root, path);
    }
}

/// <summary>
/// §9.3 fail-safes 1 and 4: every registry value the Guard changes is written to a journal on disk (with its old value)
/// <b>before</b> it is changed, so a crash, power cut or reboot can always be undone. <see cref="Restore"/> puts the old
/// values back and deletes the journal once everything is restored; a user's values wait (in the journal) until that
/// user's hive is loaded again.
/// </summary>
public sealed class PolicyJournal(string path, IRegistryAccess registry)
{
    public sealed record Entry(string Key, string Name, int? Previous);

    public string Path { get; } = path;

    public bool HasPending => File.Exists(Path) && Load().Count > 0;

    /// <summary>Records the old values, then sets the new ones. Values already recorded keep their original old value.</summary>
    public void Apply(IReadOnlyList<PolicyValue> values)
    {
        var entries = Load();
        foreach (var value in values)
        {
            if (entries.Any(e => Same(e, value.Key, value.Name))) continue;
            entries.Add(new Entry(value.Key, value.Name, registry.Get(value.Key, value.Name)));
        }
        Save(entries);
        foreach (var value in values) registry.Set(value.Key, value.Name, value.Value);
    }

    /// <summary>Puts every recorded value back. Returns how many entries still wait for their hive.</summary>
    public int Restore()
    {
        var entries = Load();
        if (entries.Count == 0)
        {
            Delete();
            return 0;
        }
        var waiting = new List<Entry>();
        foreach (var entry in entries)
        {
            if (!registry.HiveAvailable(entry.Key))
            {
                waiting.Add(entry);
                continue;
            }
            try
            {
                if (entry.Previous is { } previous) registry.Set(entry.Key, entry.Name, previous);
                else registry.Delete(entry.Key, entry.Name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                waiting.Add(entry);
            }
        }
        if (waiting.Count == 0) Delete();
        else Save(waiting);
        return waiting.Count;
    }

    private static bool Same(Entry e, string key, string name) =>
        e.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    private List<Entry> Load()
    {
        try
        {
            var entries = File.Exists(Path) ? JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(Path)) ?? [] : [];
            return [.. entries.Where(e => e is not null && e.Key is not null && e.Name is not null && PolicyKeys.IsKnown(e.Key, e.Name, e.Previous))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void Save(List<Entry> entries)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, entries);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, Path, overwrite: true);
    }

    private void Delete()
    {
        if (File.Exists(Path)) File.Delete(Path);
    }
}
