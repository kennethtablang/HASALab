using System.IO;
using System.Text.Json;

namespace HasaLab.Student.Services;

/// <summary>
/// §10.2: which problems of a session are behind the Privacy Shield, and which the teacher revealed, kept in the
/// session's folder so a restart doesn't uncover a solved problem (and a revealed one stays revealed).
/// </summary>
public sealed class ShieldStore(string path)
{
    private sealed record State(Dictionary<int, string> Shielded, HashSet<int> Revealed);

    private readonly State _state = Load(path);

    /// <summary>Shielded problems and why ("solved", "submitted", "samples").</summary>
    public IReadOnlyDictionary<int, string> Shielded => _state.Shielded;

    public bool IsRevealed(int problemId) => _state.Revealed.Contains(problemId);

    /// <summary>Shields a problem unless the teacher already revealed it. Returns whether it is shielded now.</summary>
    public bool Shield(int problemId, string reason)
    {
        if (_state.Revealed.Contains(problemId)) return false;
        if (_state.Shielded.TryAdd(problemId, reason)) Save();
        return true;
    }

    public void Reveal(int problemId)
    {
        _state.Shielded.Remove(problemId);
        _state.Revealed.Add(problemId);
        Save();
    }

    private static State Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<State>(File.ReadAllText(path)) is { } state)
                return new State(state.Shielded ?? [], state.Revealed ?? []);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }
        return new State([], []);
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(_state));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The shield still holds for this run.
        }
    }
}
