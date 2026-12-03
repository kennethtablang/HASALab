using HasaLab.Core.Abstractions;
using HasaLab.Core.Enums;
using HasaLab.Judge.Runners;
using HasaLab.Judge.Toolchains;

namespace HasaLab.Judge;

/// <summary>Picks the <see cref="ILanguageRunner"/> for a language (Strategy + Factory, §12.7).</summary>
public sealed class RunnerFactory
{
    private readonly Dictionary<LanguageId, ILanguageRunner> _runners;

    public RunnerFactory(ToolchainLocator toolchains, JudgeOptions options)
        : this(
        [
            new CRunner(toolchains, options),
            new CppRunner(toolchains, options),
            new CSharpRoslynRunner(toolchains, options),
            new JavaRunner(toolchains, options),
            new PythonRunner(toolchains, options),
            new PhpRunner(toolchains, options),
            new JavaScriptRunner(toolchains, options),
        ])
    {
        Toolchains = toolchains;
    }

    public RunnerFactory(IEnumerable<ILanguageRunner> runners) =>
        _runners = runners.ToDictionary(r => r.Language);

    public ToolchainLocator? Toolchains { get; }

    public ILanguageRunner Get(LanguageId language) =>
        _runners.TryGetValue(language, out var r) ? r : throw new NotSupportedException($"No runner for {language}.");

    public IEnumerable<LanguageId> AvailableLanguages => _runners.Values.Where(r => r.IsAvailable).Select(r => r.Language);
}
