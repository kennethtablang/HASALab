using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace HasaLab.Mentor;

/// <summary>
/// Cloud provider: Claude through the official Anthropic SDK (§13.7). Credentials come from the standard
/// places the SDK reads (<c>ANTHROPIC_API_KEY</c>, or a profile saved by <c>ant auth login</c>), so no key is
/// stored in HASA Lab's own settings files.
/// </summary>
public sealed class ClaudeMentor : ICodeMentor, IRubricEvaluator
{
    public const string DefaultModel = "claude-opus-5-5";

    private readonly AnthropicClient _client;
    private readonly string _model;

    public ClaudeMentor(string? model = null, AnthropicClient? client = null)
    {
        _model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
        _client = client ?? new AnthropicClient { Timeout = TimeSpan.FromSeconds(90) };
    }

    public string Name => "Claude (cloud)";
    public string ModelId => _model;
    public bool IsLocal => false;

    /// <summary>§13.7.4: the rubric evaluation with structured output; the caller validates the JSON.</summary>
    public async Task<(string Json, int? InputTokens, int? OutputTokens)> EvaluateRawAsync(EvaluationRequest request, CancellationToken ct = default)
    {
        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 16000,
            System = EvaluationPrompt.SystemPrompt(request.LanguageName, request.FeedbackLanguage),
            Messages = [new BetaUserMessageParam { Content = EvaluationPrompt.UserMessage(request) }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = EvaluationPrompt.Schema },
            },
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
        };
        var response = await SendAsync(parameters, ct);
        var text = string.Concat(response.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        return (text, (int?)response.Usage?.InputTokens, (int?)response.Usage?.OutputTokens);
    }

    private async Task<BetaMessage> SendAsync(MessageCreateParams parameters, CancellationToken ct)
    {
        BetaMessage response;
        try
        {
            response = await _client.Beta.Messages.Create(parameters, ct);
        }
        catch (AnthropicUnauthorizedException e)
        {
            throw new MentorUnavailableException("The cloud AI isn't signed in on this computer. Ask your instructor to set it up.", e);
        }
        catch (AnthropicRateLimitException e)
        {
            throw new MentorUnavailableException("The cloud AI is busy right now. Try again in a minute.", e);
        }
        catch (AnthropicServiceException e)
        {
            throw new MentorUnavailableException("The cloud AI couldn't answer this time. Try again later.", e);
        }
        catch (AnthropicIOException e)
        {
            throw new MentorUnavailableException("Can't reach the cloud AI. Check the internet connection.", e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MentorUnavailableException("The cloud AI took too long to answer. Try again.", e);
        }
        if (response.StopReason == "refusal") throw new MentorUnavailableException("The AI declined to review this code.");
        if (response.StopReason == "max_tokens") throw new MentorUnavailableException("The AI's answer was too long and got cut off. Try again.");
        return response;
    }

    public async Task<MentorReview> ReviewAsync(MentorRequest request, CancellationToken ct = default)
    {
        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 16000,
            System = MentorPrompt.SystemPrompt(request.FeedbackLanguage),
            Messages = [new BetaUserMessageParam { Content = MentorPrompt.UserMessage(request) }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = MentorPrompt.Schema },
            },
            // If the model declines for policy reasons, the API retries on a suitable fallback model in the same call.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
        };

        BetaMessage response;
        try
        {
            response = await _client.Beta.Messages.Create(parameters, ct);
        }
        catch (AnthropicUnauthorizedException e)
        {
            throw new MentorUnavailableException("The cloud AI isn't signed in on this computer. Ask your instructor to set it up.", e);
        }
        catch (AnthropicRateLimitException e)
        {
            throw new MentorUnavailableException("The cloud AI is busy right now. Try again in a minute.", e);
        }
        catch (AnthropicServiceException e)
        {
            throw new MentorUnavailableException("The cloud AI couldn't answer this time. Try again later.", e);
        }
        catch (AnthropicIOException e)
        {
            throw new MentorUnavailableException("Can't reach the cloud AI. Check the internet connection.", e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MentorUnavailableException("The cloud AI took too long to answer. Try again.", e);
        }

        if (response.StopReason == "refusal")
            throw new MentorUnavailableException("The AI declined to review this code.");
        if (response.StopReason == "max_tokens")
            throw new MentorUnavailableException("The AI's answer was too long and got cut off. Try again.");

        var text = string.Concat(response.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        try
        {
            return MentorPrompt.Parse(text, request.StudentCode, Name);
        }
        catch (JsonException e)
        {
            throw new MentorUnavailableException("The AI's answer couldn't be read. Try again.", e);
        }
    }
}
