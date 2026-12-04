using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HasaLab.Student.Services;

/// <summary>FR-S-05 status badges. "Solved" means every sample case passed on a Run.</summary>
public enum ProblemStatus { NotStarted, Attempted, Solved }

/// <summary>
/// Remembers each problem's status for this Windows account: the practice bank by default, or one live session's
/// activity (its own file, because activity problems are numbered by the Hub's database, not the bank).
/// </summary>
public sealed class ProgressStore
{
    public static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "student-progress.json");

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly string _filePath;
    private readonly Dictionary<int, ProblemStatus> _status;

    public ProgressStore(string? filePath = null)
    {
        _filePath = filePath ?? DefaultPath;
        try
        {
            _status = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<Dictionary<int, ProblemStatus>>(File.ReadAllText(_filePath), Json) ?? []
                : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            _status = [];
        }
    }

    public event Action<int, ProblemStatus>? Changed;

    public ProblemStatus Get(int problemId) => _status.GetValueOrDefault(problemId);

    /// <summary>
    /// Records a run (practice: all samples passed = solved) or an official verdict (session: accepted = solved).
    /// A solved problem stays solved even if a later attempt fails.
    /// </summary>
    public void RecordRun(int problemId, bool solved)
    {
        var next = solved ? ProblemStatus.Solved : ProblemStatus.Attempted;
        var current = Get(problemId);
        if (current == ProblemStatus.Solved || current == next) return;
        _status[problemId] = next;
        Changed?.Invoke(problemId, next);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(_status, Json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Progress is a convenience; a read-only profile must not break Run.
        }
    }
}
