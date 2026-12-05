using HasaLab.Core.Enums;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Student.Services;

/// <summary>FR-S-21: what the connection indicator shows.</summary>
public enum HubLinkState { Offline, Connecting, Connected, Reconnecting }

/// <summary>A refusal or failure with a message that can be shown to the student as is.</summary>
public sealed class HubClientException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
    public const string Unreachable = "unreachable";
}

/// <summary>
/// HASA Student's side of HASA Hub (§15): finds the Hub on the LAN (FR-S-01), registers and signs in over REST, then
/// holds the SignalR connection: Register, JoinSession, the 5-second Heartbeat, and the teacher's messages.
/// The sign-in token stays in memory only and is never written to disk (§3.3). Events are raised on a background
/// thread; the UI marshals them.
/// </summary>
public sealed class HubClient : IAsyncDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(5);

    private readonly Func<HttpMessageHandler>? _handlerFactory;
    private readonly HttpTransportType _transports;
    private readonly string _machineName;
    private readonly string _appVersion;
    private HttpClient? _http;
    private HubConnection? _connection;
    private string? _token;
    private string? _sessionPin;
    private Timer? _heartbeat;
    private bool _signedOutElsewhere;

    /// <param name="handlerFactory">Tests pass the test server's handler; normally the default network stack.</param>
    public HubClient(string machineName, string appVersion, Func<HttpMessageHandler>? handlerFactory = null,
        HttpTransportType transports = HttpTransportType.WebSockets | HttpTransportType.LongPolling)
    {
        _machineName = machineName;
        _appVersion = appVersion;
        _handlerFactory = handlerFactory;
        _transports = transports;
    }

    public Uri? BaseAddress { get; private set; }
    public HubInfo? Info { get; private set; }
    public LoginResponse? Account { get; private set; }
    public SessionInfo? Session { get; private set; }
    public HubLinkState State { get; private set; }
    public bool IsSignedIn => _token is not null;

    /// <summary>The problem the student has open, sent with each heartbeat.</summary>
    public Func<int?>? ActiveProblem { get; set; }

    public event Action<HubLinkState>? StateChanged;
    public event Action<IReadOnlyList<StudentProblem>>? ActivityLoaded;
    public event Action<SessionInfo>? SessionStarted;
    public event Action<string?>? LockScreen;
    public event Action? UnlockScreen;
    public event Action<string, BroadcastSeverity>? Broadcast;
    public event Action<SessionTimer>? TimerUpdated;

    /// <summary>§10.2: the teacher lifted the Privacy Shield (one problem, or all when null).</summary>
    public event Action<int?>? RevealProblem;

    /// <summary>FR-T-18: the teacher released the lockdown on every PC.</summary>
    public event Action<string>? ReleaseLockdown;

    /// <summary>A heartbeat reached HASA Hub (§9.3 fail-safe 2 counts silence from the last one).</summary>
    public event Action? HubAnswered;

    /// <summary>
    /// FR-S-14 / FR-T-14: the Hub asks for the last code. Called on the connection's thread; returns what to submit (the
    /// UI collects it synchronously). The submission then goes out in the background.
    /// </summary>
    public Func<IReadOnlyList<SubmitRequest>>? CollectFinalCode { get; set; }

    /// <summary>The Hub asked for the last code (with its reason for the student); the receipts follow, or an error message.</summary>
    public event Action<string>? ForceSubmitRequested;
    public event Action<IReadOnlyList<SubmitReceipt>, string?>? FinalSubmitted;
    public event Action<string>? SessionEnded;
    /// <summary>This account connected from another PC; this one has been signed out.</summary>
    public event Action<string>? SignedOutElsewhere;
    /// <summary>An official verdict (FR-S-09).</summary>
    public event Action<VerdictReport>? VerdictReady;
    /// <summary>§13.8: the teacher returned work ("New feedback available").</summary>
    public event Action<WorkReturnedNotice>? WorkReturned;
    /// <summary>FR-T-35: the teacher answered a clarification request about this submission.</summary>
    public event Action<long>? ClarificationAnswered;

    /// <summary>§18.3: the teacher pushed an update to the lab (install it from <see cref="UpdateFeed"/>).</summary>
    public event Action<UpdateNotice>? UpdateAvailable;

    /// <summary>The Hub's update feed, <c>http://{hub}/update/</c>, once connected.</summary>
    public Uri? UpdateFeed => BaseAddress is null ? null : new Uri(BaseAddress, LabUpdateRoutes.Feed);
    /// <summary>After a reconnect the session was joined again; carries fresh standings (and any verdicts missed meanwhile).</summary>
    public event Action<JoinSessionResult>? SessionRejoined;

    // ── Finding the Hub (FR-S-01) ──────────────────────────────────────────────────

    /// <summary>
    /// Accepts what a student or technician types: <c>teacher-pc</c>, <c>192.168.1.10</c>, <c>192.168.1.10:5080</c> or a full
    /// <c>http://</c> address. The port defaults to 5080.
    /// </summary>
    public static Uri? ParseAddress(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Equals("auto", StringComparison.OrdinalIgnoreCase)) return null;
        if (!text.Contains("://")) text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0) return null;
        var port = uri.IsDefaultPort && !text.Contains($":{uri.Port}") ? LabHubRoutes.HttpPort : uri.Port;
        return new UriBuilder(uri.Scheme, uri.Host, port, "/").Uri;
    }

    /// <summary>
    /// Uses <paramref name="address"/> when the lab set one, otherwise asks the LAN (UDP broadcast). Returns the Hub's
    /// details, or null when none answered.
    /// </summary>
    public async Task<HubInfo?> FindAsync(string? address, TimeSpan discoveryTimeout, CancellationToken ct = default)
    {
        if (ParseAddress(address) is { } fixedAddress) return await ProbeAsync(fixedAddress, ct);

        IReadOnlyList<DiscoveredHub> found;
        try
        {
            found = await HubDiscovery.FindAsync(discoveryTimeout, ct: ct);
        }
        catch (System.Net.Sockets.SocketException)
        {
            return null;   // no network
        }
        foreach (var hub in found)
            if (await ProbeAsync(hub.BaseAddress, ct) is { } info) return info;
        return null;
    }

    /// <summary>Checks that a HASA Hub answers at <paramref name="address"/> and, if so, uses it from now on.</summary>
    public async Task<HubInfo?> ProbeAsync(Uri address, CancellationToken ct = default)
    {
        var http = CreateHttp(address, TimeSpan.FromSeconds(4));
        try
        {
            var info = await http.GetFromJsonAsync<HubInfo>("api/hub", Json, ct);
            if (info is null) { http.Dispose(); return null; }
            _http?.Dispose();
            _http = http;
            BaseAddress = address;
            Info = info;
            return info;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            http.Dispose();
            return null;
        }
    }

    // ── Accounts (§3.2, §3.3) ──────────────────────────────────────────────────────

    public Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        PostAsync<RegisterResponse>("api/auth/register", request, authorized: false, ct);

    /// <summary>
    /// Signs in and keeps the token in memory. Doesn't connect yet: check <see cref="LoginResponse.MustChangePassword"/>
    /// and <see cref="LoginResponse.ActiveOnMachine"/> first, then call <see cref="ConnectAsync"/>.
    /// </summary>
    public async Task<LoginResponse> LoginAsync(string login, string password, CancellationToken ct = default)
    {
        var response = await PostAsync<LoginResponse>("api/auth/login", new LoginRequest(login.Trim(), password, _machineName), authorized: false, ct);
        _token = response.AccessToken;
        Account = response;
        _signedOutElsewhere = false;
        return response;
    }

    /// <summary>Changes the password, then signs in again with it so the new token no longer requires a change.</summary>
    public async Task<LoginResponse> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var username = Account?.Username ?? throw new HubClientException("signed_out", "Sign in first.");
        await PostAsync<JsonElement>("api/auth/change-password", new ChangePasswordRequest(currentPassword, newPassword), authorized: true, ct);
        return await LoginAsync(username, newPassword, ct);
    }

    /// <summary>Forgets the token and closes the connection.</summary>
    public async Task SignOutAsync()
    {
        _token = null;
        Account = null;
        EndSession();
        await StopConnectionAsync();
        SetState(HubLinkState.Offline);
    }

    // ── My Work (§13.8, §15.4, FR-S-18–20) ───────────────────────────────────────────

    /// <summary>Work the teacher has returned, newest session first.</summary>
    public Task<IReadOnlyList<MyWorkActivity>> GetMyWorkAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<MyWorkActivity>>(HttpMethod.Get, MyWorkRoutes.List, null, authorized: true, ct);

    /// <summary>One returned problem; opening it marks it (and any reply) as read.</summary>
    public Task<MyWorkDetail> GetMyWorkDetailAsync(long submissionId, CancellationToken ct = default) =>
        SendAsync<MyWorkDetail>(HttpMethod.Get, MyWorkRoutes.Detail(submissionId), null, authorized: true, ct);

    /// <summary>FR-S-20: asks the teacher about a returned problem.</summary>
    public Task<MyWorkClarification> ClarifyAsync(long submissionId, string message, CancellationToken ct = default) =>
        PostAsync<MyWorkClarification>(MyWorkRoutes.Clarify(submissionId), new ClarifyRequest(message), authorized: true, ct);

    // ── Live connection (§15.1, §15.2) ─────────────────────────────────────────────

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_token is null || BaseAddress is null) throw new HubClientException("signed_out", "Sign in first.");
        await StopConnectionAsync();

        var url = new Uri(BaseAddress, $"{LabHubRoutes.Hub.TrimStart('/')}?machine={Uri.EscapeDataString(_machineName)}");
        var connection = new HubConnectionBuilder()
            .WithUrl(url, o =>
            {
                o.AccessTokenProvider = () => Task.FromResult<string?>(_token);
                o.Transports = _transports;
                if (_handlerFactory is not null) o.HttpMessageHandlerFactory = _ => _handlerFactory();
            })
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

        connection.On<SessionInfo>(nameof(ILabHubClient.SessionStarted), s => SessionStarted?.Invoke(s));
        connection.On<IReadOnlyList<StudentProblem>>(nameof(ILabHubClient.ActivityLoaded), p => ActivityLoaded?.Invoke(p));
        connection.On<string?>(nameof(ILabHubClient.LockScreen), m => LockScreen?.Invoke(m));
        connection.On(nameof(ILabHubClient.UnlockScreen), () => UnlockScreen?.Invoke());
        connection.On<string, BroadcastSeverity>(nameof(ILabHubClient.Broadcast), (m, s) => Broadcast?.Invoke(m, s));
        connection.On<SessionTimer>(nameof(ILabHubClient.TimerUpdated), t => TimerUpdated?.Invoke(t));
        connection.On<string>(nameof(ILabHubClient.ReleaseLockdown), reason => ReleaseLockdown?.Invoke(reason));
        connection.On<int?>(nameof(ILabHubClient.RevealProblem), id => RevealProblem?.Invoke(id));
        connection.On<string>(nameof(ILabHubClient.ForceSubmit), reason =>
        {
            // Collected now, before a SessionEnded that may follow; sent without blocking this handler (an invoke
            // awaited inside a handler would wait for a reply this connection can't read until the handler returns).
            ForceSubmitRequested?.Invoke(reason);
            var requests = CollectFinalCode?.Invoke() ?? [];
            _ = SubmitFinalAsync(connection, requests);
        });
        connection.On<string>(nameof(ILabHubClient.SessionEnded), summary =>
        {
            EndSession();
            SessionEnded?.Invoke(summary);
        });
        connection.On<VerdictReport>(nameof(ILabHubClient.VerdictReady), r => VerdictReady?.Invoke(r));
        connection.On<WorkReturnedNotice>(nameof(ILabHubClient.WorkReturned), n => WorkReturned?.Invoke(n));
        connection.On<long>(nameof(ILabHubClient.ClarificationAnswered), id => ClarificationAnswered?.Invoke(id));
        connection.On<UpdateNotice>(nameof(ILabHubClient.UpdateAvailable), n => UpdateAvailable?.Invoke(n));
        connection.On<string>(nameof(ILabHubClient.SignedOutElsewhere), machine =>
        {
            _signedOutElsewhere = true;
            _token = null;
            Account = null;
            EndSession();
            SignedOutElsewhere?.Invoke(machine);
        });

        connection.Reconnecting += _ => { SetState(HubLinkState.Reconnecting); return Task.CompletedTask; };
        connection.Reconnected += async _ =>
        {
            SetState(HubLinkState.Connected);
            await AnnounceAsync(connection);
            // A new connection isn't in the session's group yet: join again with the same PIN.
            if (_sessionPin is { } pin)
            {
                try { SessionRejoined?.Invoke(await connection.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), pin)); }
                catch (HubException) { EndSession(); }
            }
        };
        connection.Closed += _ =>
        {
            if (ReferenceEquals(_connection, connection)) SetState(HubLinkState.Offline);
            return Task.CompletedTask;
        };

        _connection = connection;
        SetState(HubLinkState.Connecting);
        try
        {
            await connection.StartAsync(ct);
            await AnnounceAsync(connection);
            SetState(HubLinkState.Connected);
        }
        catch (Exception e) when (e is HttpRequestException or TimeoutException or InvalidOperationException or OperationCanceledException)
        {
            SetState(HubLinkState.Offline);
            throw Unreachable(e);
        }
    }

    /// <summary>FR-S-04: joins the live session with the PIN on the projector and returns its activity.</summary>
    public async Task<JoinSessionResult> JoinSessionAsync(string pin, CancellationToken ct = default)
    {
        if (_connection is not { State: HubConnectionState.Connected } connection)
            throw new HubClientException(HubClientException.Unreachable, "Not connected to HASA Hub. Wait a moment and try again.");
        pin = new string(pin.Where(char.IsAsciiDigit).ToArray());
        try
        {
            var result = await connection.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), pin, ct);
            _sessionPin = pin;
            Session = result.Session;
            _heartbeat?.Dispose();
            _heartbeat = new Timer(_ => _ = SendHeartbeatAsync(), null, HeartbeatInterval, HeartbeatInterval);
            return result;
        }
        catch (HubException e)
        {
            throw new HubClientException("join_refused", CleanHubMessage(e.Message));
        }
    }

    /// <summary>FR-S-09: queues the code for official judging. The verdict arrives through <see cref="VerdictReady"/>.</summary>
    public async Task<SubmitReceipt> SubmitAsync(SubmitRequest request, CancellationToken ct = default)
    {
        var connection = LiveConnection();
        try
        {
            return await connection.InvokeAsync<SubmitReceipt>(nameof(ILabHubServer.Submit), request, ct);
        }
        catch (HubException e)
        {
            throw new HubClientException("submit_refused", CleanHubMessage(e.Message));
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException)
        {
            throw Unreachable(e);
        }
    }

    /// <summary>The verdict of one of this student's submissions, or null while it is still being judged.</summary>
    public async Task<VerdictReport?> GetSubmissionAsync(long submissionId, CancellationToken ct = default)
    {
        var connection = LiveConnection();
        try
        {
            return await connection.InvokeAsync<VerdictReport?>(nameof(ILabHubServer.GetSubmission), submissionId, ct);
        }
        catch (HubException e)
        {
            throw new HubClientException("not_found", CleanHubMessage(e.Message));
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException)
        {
            throw Unreachable(e);
        }
    }

    private async Task SubmitFinalAsync(HubConnection connection, IReadOnlyList<SubmitRequest> requests)
    {
        if (requests.Count == 0)
        {
            FinalSubmitted?.Invoke([], null);
            return;
        }
        try
        {
            FinalSubmitted?.Invoke(await connection.InvokeAsync<IReadOnlyList<SubmitReceipt>>(nameof(ILabHubServer.SubmitFinal), requests), null);
        }
        catch (HubException e)
        {
            FinalSubmitted?.Invoke([], CleanHubMessage(e.Message));
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or OperationCanceledException)
        {
            FinalSubmitted?.Invoke([], "Your code couldn't be sent to HASA Hub. It's saved on this PC; tell your instructor.");
        }
    }

    /// <summary>FR-T-12: the code on screen, for the teacher's live view. Best effort: nothing happens when offline.</summary>
    public Task SendCodeAsync(CodeUpdate update) => SendQuietlyAsync(nameof(ILabHubServer.CodeChanged), update);

    /// <summary>FR-T-12: mirrors a local Run to the teacher.</summary>
    public Task SendRunAsync(RunMirror run) => SendQuietlyAsync(nameof(ILabHubServer.RunCompleted), run);

    /// <summary>§9: tells the teacher whether this PC is locked down.</summary>
    public Task SendLockdownAsync(LockdownStatus status) => SendQuietlyAsync(nameof(ILabHubServer.LockdownChanged), status);

    /// <summary>FR-T-15.</summary>
    public Task ReportViolationAsync(ViolationType type, string? details) =>
        _connection is { State: HubConnectionState.Connected } connection && Session is not null
            ? Quietly(connection.SendAsync(nameof(ILabHubServer.ReportViolation), type, details))
            : Task.CompletedTask;

    private Task SendQuietlyAsync(string method, object argument) =>
        _connection is { State: HubConnectionState.Connected } connection && Session is not null
            ? Quietly(connection.SendAsync(method, argument))
            : Task.CompletedTask;

    private static async Task Quietly(Task send)
    {
        try
        {
            await send;
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or OperationCanceledException or HubException)
        {
            // Live view and violation reports are best effort.
        }
    }

    private HubConnection LiveConnection() =>
        _connection is { State: HubConnectionState.Connected } connection
            ? connection
            : throw new HubClientException(HubClientException.Unreachable, "Not connected to HASA Hub. Wait until it reconnects, then try again.");

    private async Task SendHeartbeatAsync()
    {
        if (_connection is not { State: HubConnectionState.Connected } connection || Session is null) return;
        try
        {
            await connection.InvokeAsync(nameof(ILabHubServer.Heartbeat), DateTimeOffset.UtcNow, ActiveProblem?.Invoke());
            HubAnswered?.Invoke();
        }
        catch (Exception e) when (e is HubException or InvalidOperationException or OperationCanceledException or HttpRequestException)
        {
            // Missed heartbeats only make the seat look idle on the teacher's screen.
        }
    }

    private async Task AnnounceAsync(HubConnection connection) =>
        await connection.InvokeAsync(nameof(ILabHubServer.Register), _machineName, _appVersion);

    private void EndSession()
    {
        _heartbeat?.Dispose();
        _heartbeat = null;
        _sessionPin = null;
        Session = null;
    }

    private async Task StopConnectionAsync()
    {
        var connection = _connection;
        _connection = null;
        if (connection is not null) await connection.DisposeAsync();
    }

    private void SetState(HubLinkState state)
    {
        if (_signedOutElsewhere && state != HubLinkState.Offline) return;
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(state);
    }

    /// <summary>
    /// SignalR prefixes a server's <c>HubException</c> with "An unexpected error occurred invoking 'X' on the server.
    /// HubException: ". The part after it is the Hub's user-safe message.
    /// </summary>
    public static string CleanHubMessage(string message)
    {
        const string marker = "HubException: ";
        var i = message.IndexOf(marker, StringComparison.Ordinal);
        return i >= 0 ? message[(i + marker.Length)..] : message.Contains("unauthorized", StringComparison.OrdinalIgnoreCase)
            ? "Only student accounts can join a session." : message;
    }

    // ── REST plumbing ──────────────────────────────────────────────────────────────

    private HttpClient CreateHttp(Uri address, TimeSpan timeout) =>
        new(_handlerFactory?.Invoke() ?? new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(4) }, disposeHandler: true)
        {
            BaseAddress = address,
            Timeout = timeout,
        };

    private Task<T> PostAsync<T>(string route, object body, bool authorized, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Post, route, body, authorized, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string route, object? body, bool authorized, CancellationToken ct)
    {
        if (_http is null || BaseAddress is null)
            throw new HubClientException(HubClientException.Unreachable, "HASA Hub hasn't been found yet. Check that the teacher's PC is on.");
        using var request = new HttpRequestMessage(method, route) { Content = body is null ? null : JsonContent.Create(body, options: Json) };
        if (authorized) request.Headers.Authorization = new("Bearer", _token);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw Unreachable(e);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
                return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;

            ApiError? error = null;
            try { error = await response.Content.ReadFromJsonAsync<ApiError>(Json, ct); }
            catch (Exception e) when (e is JsonException or NotSupportedException) { }
            if (error is { Message.Length: > 0 }) throw new HubClientException(error.Code, error.Message);
            throw response.StatusCode == HttpStatusCode.Unauthorized
                ? new HubClientException("signed_out", "Your sign-in has expired. Sign in again.")
                : new HubClientException("http_" + (int)response.StatusCode, $"HASA Hub answered {(int)response.StatusCode} {response.ReasonPhrase}.");
        }
    }

    private HubClientException Unreachable(Exception e) =>
        new(HubClientException.Unreachable, $"Can't reach HASA Hub at {BaseAddress?.Authority ?? "the teacher's PC"}. Check the network, or ask your instructor.");

    public async ValueTask DisposeAsync()
    {
        EndSession();
        await StopConnectionAsync();
        _http?.Dispose();
    }
}
