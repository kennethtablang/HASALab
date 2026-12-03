using System.Text.Json;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;

namespace HasaLab.Core.Content;

/// <summary>A module of the curriculum (§5), e.g. "Object-Oriented Programming" or the "C# Track".</summary>
public sealed record CurriculumModule(byte Id, string Name, string Description);

/// <summary>
/// One topic (§14.2 Topic). <see cref="LanguageSlug"/> is null for language-independent topics
/// (procedural, OOP, event-driven); language-track topics belong to one language.
/// </summary>
public sealed record CurriculumTopic(
    string Code,
    string Title,
    byte Module,
    string Description,
    string? LanguageSlug = null,
    DifficultyLevel? TypicalMin = null,
    DifficultyLevel? TypicalMax = null)
{
    public LanguageInfo? Language => LanguageSlug is null ? null : LanguageInfo.FindBySlug(LanguageSlug);
}

public sealed record Curriculum(IReadOnlyList<CurriculumModule> Modules, IReadOnlyList<CurriculumTopic> Topics)
{
    public CurriculumTopic? FindTopic(string code) =>
        Topics.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));

    public CurriculumModule? FindModule(byte id) => Modules.FirstOrDefault(m => m.Id == id);

    public static Curriculum Load(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<Curriculum>(json, ContentJson.Options)
               ?? throw new InvalidDataException($"{path} is empty.");
    }
}
