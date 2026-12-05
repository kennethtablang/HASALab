using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HasaLab.Mentor;

/// <summary>
/// The free-forever provider (§13.7.3): an open-source code model served by Ollama on this PC, the teacher PC or
/// an "AI PC" on the LAN. No account, no API key, no internet and no usage fees. Uses Ollama's <c>/api/chat</c>
/// with the same JSON schema as the cloud provider, at temperature 0.
/// </summary>
public sealed class OllamaMentor : ICodeMentor, IRubricEvaluator
{
    private readonly HttpClient _http;
    private readonly string _model;

    public OllamaMentor(Uri endpoint, string model, HttpClient? http = null)
    {
        _model = model;
        _http = http ?? new HttpClient { Timeout = EvaluationTimeout + TimeSpan.FromMinutes(1) };
        _http.BaseAddress ??= endpoint;
        Endpoint = endpoint;
    }

    public Uri Endpoint { get; }
    public string Name => $"Free local AI ({_model})";
    public string ModelId => _model;
    public bool IsLocal => true;

    /// <summary>A rubric evaluation is longer work than a hint: on a CPU-only PC a 7B model can need several minutes.</summary>
    public static readonly TimeSpan EvaluationTimeout = TimeSpan.FromMinutes(10);

    /// <summary>A student waiting for "Find my mistakes" gets an answer or an explanation within 3 minutes.</summary>
    public static readonly TimeSpan HintTimeout = TimeSpan.FromMinutes(3);

    private sealed record ChatMessage(string Role, string Content);
    private sealed record ChatResponse(
        ChatMessage? Message,
        [property: JsonPropertyName("prompt_eval_count")] int? PromptEvalCount = null,
        [property: JsonPropertyName("eval_count")] int? EvalCount = null);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<MentorReview> ReviewAsync(MentorRequest request, CancellationToken ct = default)
    {
        var body = new
        {
            model = _model,
            stream = false,
            format = MentorPrompt.Schema,
            options = new { temperature = 0 },
            messages = new[]
            {
                new ChatMessage("system", MentorPrompt.SystemPrompt(request.FeedbackLanguage)),
                new ChatMessage("user", MentorPrompt.UserMessage(request)),
            },
        };

        ChatResponse? reply;
        try
        {
            // A sized body (not chunked) works with every Ollama/LM Studio version and with LAN proxies.
            using var content = new StringContent(JsonSerializer.Serialize(body, Json), System.Text.Encoding.UTF8, "application/json");
            using var hintTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            hintTimeout.CancelAfter(HintTimeout);
            using var response = await _http.PostAsync(new Uri(Endpoint, "api/chat"), content, hintTimeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new MentorUnavailableException(
                    $"The free AI answered with an error ({(int)response.StatusCode}). Is the model \"{_model}\" downloaded (ollama pull {_model})?");
            reply = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, ct);
        }
        catch (HttpRequestException e)
        {
            throw new MentorUnavailableException(
                $"The free AI isn't running at {Endpoint.Authority}. Ask your instructor to start it.", e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MentorUnavailableException("The free AI took too long to answer. A smaller model or a faster PC helps.", e);
        }

        try
        {
            return MentorPrompt.Parse(reply?.Message?.Content ?? "", request.StudentCode, Name);
        }
        catch (JsonException e)
        {
            throw new MentorUnavailableException("The free AI's answer couldn't be read. Try again.", e);
        }
    }

    /// <summary>§13.7.4: the rubric evaluation, same endpoint, schema-constrained output, temperature 0.</summary>
    public async Task<(string Json, int? InputTokens, int? OutputTokens)> EvaluateRawAsync(EvaluationRequest request, CancellationToken ct = default)
    {
        var body = new
        {
            model = _model,
            stream = false,
            format = EvaluationPrompt.Schema,
            options = new { temperature = 0 },
            messages = new[]
            {
                new ChatMessage("system", EvaluationPrompt.SystemPrompt(request.LanguageName, request.FeedbackLanguage)),
                new ChatMessage("user", EvaluationPrompt.UserMessage(request)),
            },
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(EvaluationTimeout);
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body, Json), System.Text.Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(new Uri(Endpoint, "api/chat"), content, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new MentorUnavailableException($"The free AI answered with an error ({(int)response.StatusCode}). Is \"{_model}\" downloaded (ollama pull {_model})?");
            var reply = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, timeout.Token);
            return (reply?.Message?.Content ?? "", reply?.PromptEvalCount, reply?.EvalCount);
        }
        catch (HttpRequestException e)
        {
            throw new MentorUnavailableException($"The free AI isn't running at {Endpoint.Authority}.", e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new MentorUnavailableException("The free AI took too long to evaluate. A smaller model or a faster PC helps.", e);
        }
    }

    /// <summary>True when the Ollama server answers (quick check, 2 s).</summary>
    public async Task<bool> IsReachableAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            using var response = await _http.GetAsync(new Uri(Endpoint, "api/tags"), cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }
}
