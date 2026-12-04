namespace HasaLab.Mentor;

/// <summary>
/// Which AI HASA Mentor uses (FR-T-29).
/// <list type="bullet">
/// <item><see cref="Local"/> (default): only the free, open-source model on the lab's own hardware. Never costs money.</item>
/// <item><see cref="Auto"/>: the free local model first; the paid cloud AI only as a backup, and only if it is signed in.</item>
/// <item><see cref="Cloud"/>: only the paid cloud AI (Claude).</item>
/// <item><see cref="Off"/>: no AI; compiler and runtime errors are still marked.</item>
/// </list>
/// </summary>
public enum MentorMode { Local, Auto, Cloud, Off }

/// <summary>
/// Provider settings (FR-T-29). The defaults point at the free-forever AI (§13.7.3): Ollama (MIT licence) on this
/// PC serving Qwen2.5-Coder 7B (Apache 2.0). In a lab, <c>LocalEndpoint</c> usually names the AI PC instead.
/// No API key here: the cloud key, if any, stays in the Anthropic SDK's own credential store.
/// </summary>
public sealed record MentorSettings(
    MentorMode Mode = MentorMode.Local,
    string? CloudModel = null,
    string? LocalEndpoint = MentorSettings.DefaultLocalEndpoint,
    string? LocalModel = MentorSettings.DefaultLocalModel,
    string FeedbackLanguage = "English")
{
    public const string DefaultLocalEndpoint = "http://localhost:11434";
    public const string DefaultLocalModel = "qwen2.5-coder:7b";

    public bool HasLocal => !string.IsNullOrWhiteSpace(LocalEndpoint) && !string.IsNullOrWhiteSpace(LocalModel)
                            && Uri.TryCreate(LocalEndpoint, UriKind.Absolute, out _);

    /// <summary>Credentials the Anthropic SDK can find: an API key, an auth token or an <c>ant auth login</c> profile.</summary>
    public static bool CloudCredentialsLikelyPresent()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"))) return true;
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_AUTH_TOKEN"))) return true;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Directory.Exists(Path.Combine(home, ".config", "anthropic"));
    }
}

/// <summary>
/// The router (§11.2). The free local model always comes first, so the paid cloud AI is only used when the
/// free one can't answer and someone has deliberately signed the cloud in. A provider that fails falls
/// through to the next one; if none answers, the student sees why.
/// </summary>
public sealed class MentorRouter : ICodeMentor
{
    private readonly IReadOnlyList<ICodeMentor> _providers;

    public MentorRouter(MentorSettings settings)
    {
        Settings = settings;
        var providers = new List<ICodeMentor>();
        var cloud = settings.Mode is MentorMode.Cloud
                    || (settings.Mode is MentorMode.Auto && MentorSettings.CloudCredentialsLikelyPresent());
        var local = settings.Mode is MentorMode.Local or MentorMode.Auto && settings.HasLocal;
        if (local) providers.Add(new OllamaMentor(new Uri(EnsureSlash(settings.LocalEndpoint!)), settings.LocalModel!));
        if (cloud) providers.Add(new ClaudeMentor(settings.CloudModel));
        _providers = providers;
    }

    public MentorRouter(IReadOnlyList<ICodeMentor> providers, MentorSettings? settings = null)
    {
        _providers = providers;
        Settings = settings ?? new MentorSettings();
    }

    public MentorSettings Settings { get; }
    public bool IsAvailable => _providers.Count > 0;
    public string Name => _providers.Count == 0 ? "Off" : string.Join(" → ", _providers.Select(p => p.Name));

    public async Task<MentorReview> ReviewAsync(MentorRequest request, CancellationToken ct = default)
    {
        if (_providers.Count == 0)
            throw new MentorUnavailableException(Settings.Mode == MentorMode.Off
                ? "HASA Mentor is turned off on this computer."
                : "No AI is set up on this computer yet. Ask your instructor to connect one.");

        MentorUnavailableException? last = null;
        foreach (var provider in _providers)
        {
            try
            {
                return await provider.ReviewAsync(request with { FeedbackLanguage = Settings.FeedbackLanguage }, ct);
            }
            catch (MentorUnavailableException e)
            {
                last = e;
            }
        }
        throw last!;
    }

    private static string EnsureSlash(string url) => url.EndsWith('/') ? url : url + "/";
}
