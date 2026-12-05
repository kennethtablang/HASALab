using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

public enum ShellScreen { Setup, SignIn, Main }

public enum ConsolePage { Session, Sections, Activities, Problems, Results, Inbox, Ai, Updates, Lab }

/// <summary>HASA Console's window: first-run setup → sign-in → the pages, with the embedded Hub running underneath.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ConsoleHost _host;
    private readonly Dispatcher _dispatcher;

    public ShellViewModel(ConsoleHost host, ThemeService theme, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;
        Theme = theme;
        Setup = new SetupViewModel(host);
        SignIn = new SignInViewModel(host);
        Setup.Completed += () => Screen = ShellScreen.SignIn;
        SignIn.SignedIn += teacher => _ = EnterAsync(teacher);
        theme.ThemeChanged += _ => OnPropertyChanged(nameof(ThemeGlyph));
    }

    public ThemeService Theme { get; }
    public SetupViewModel Setup { get; }
    public SignInViewModel SignIn { get; }

    /// <summary>Set by the window: show a big code (Session PIN or enrollment code) for the projector.</summary>
    public Action<string, string, string>? ShowBigCode { get; set; }
    public Func<string?>? PickClassListFile { get; set; }
    public Func<string?>? PickFolder { get; set; }
    public Func<string, string?>? PickSaveFile { get; set; }
    public Func<string?>? PickPackageToOpen { get; set; }
    public Func<string, string?>? PickPackageToSave { get; set; }

    [ObservableProperty] public partial ShellScreen Screen { get; set; } = ShellScreen.Setup;
    [ObservableProperty] public partial TeacherContext? Teacher { get; set; }
    [ObservableProperty] public partial string HubStatus { get; set; } = "";
    [ObservableProperty] public partial bool HubOk { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CurrentPage))]
    public partial ConsolePage Page { get; set; }

    public SessionPageViewModel? SessionPage { get; private set; }
    public SectionsPageViewModel? SectionsPage { get; private set; }
    public ActivitiesPageViewModel? ActivitiesPage { get; private set; }
    public ProblemsPageViewModel? ProblemsPage { get; private set; }
    public ResultsPageViewModel? ResultsPage { get; private set; }
    public AiPageViewModel? AiPage { get; private set; }
    public InboxPageViewModel? InboxPage { get; private set; }
    public UpdatesPageViewModel? UpdatesPage { get; private set; }
    public LabPageViewModel? LabPage { get; private set; }

    /// <summary>"Inbox", with the number of unanswered questions (FR-T-35).</summary>
    [ObservableProperty] public partial string InboxLabel { get; set; } = "Inbox";

    public PageViewModel? CurrentPage => Page switch
    {
        ConsolePage.Session => SessionPage,
        ConsolePage.Sections => SectionsPage,
        ConsolePage.Activities => ActivitiesPage,
        ConsolePage.Problems => ProblemsPage,
        ConsolePage.Results => ResultsPage,
        ConsolePage.Ai => AiPage,
        ConsolePage.Inbox => InboxPage,
        ConsolePage.Updates => UpdatesPage,
        ConsolePage.Lab => LabPage,
        _ => null,
    };

    public string ThemeGlyph => Theme.IsDark ? "☀" : "☾";
    public string LabName => _host.Settings.EffectiveLabName;

    public Task StartAsync() => Setup.CheckAsync();

    private async Task EnterAsync(TeacherContext teacher)
    {
        Teacher = teacher;
        try
        {
            await _host.StartHubAsync();
            HubOk = true;
            HubStatus = $"HASA Hub on {_host.HubAddressText}";
        }
        catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or InvalidOperationException)
        {
            HubOk = false;
            HubStatus = "HASA Hub couldn't start: " + e.Message;
        }

        SessionPage = new SessionPageViewModel(_host, teacher, _dispatcher, Theme);
        SectionsPage = new SectionsPageViewModel(_host, teacher) { PickClassListFile = () => PickClassListFile?.Invoke() };
        ActivitiesPage = new ActivitiesPageViewModel(_host, teacher);
        ProblemsPage = new ProblemsPageViewModel(_host, teacher, Theme)
        {
            PickPackageToOpen = () => PickPackageToOpen?.Invoke(),
            PickPackageToSave = name => PickPackageToSave?.Invoke(name),
        };
        ResultsPage = new ResultsPageViewModel(_host, teacher, Theme) { PickSaveFile = name => PickSaveFile?.Invoke(name) };
        AiPage = new AiPageViewModel(_host, teacher);
        InboxPage = new InboxPageViewModel(_host, teacher);
        UpdatesPage = new UpdatesPageViewModel(_host) { PickFolder = () => PickFolder?.Invoke() };
        LabPage = new LabPageViewModel(_host, teacher);
        LabPage.DifficultiesChanged += () =>
        {
            ProblemsPage.ForgetOptions();
            _ = ProblemsPage.LoadAsync();
            _ = ActivitiesPage.ReloadBankAsync();
        };
        InboxPage.UnansweredChanged += n => InboxLabel = n > 0 ? $"Inbox ({n})" : "Inbox";
        _host.Events.ClarificationRequested += id =>
        {
            if (id == teacher.TeacherId) _dispatcher.BeginInvoke(() => _ = InboxPage.LoadAsync());
        };
        SessionPage.ShowPinRequested += (title, code, subtitle) => ShowBigCode?.Invoke(title, code, subtitle);
        SectionsPage.ShowCodeRequested += (title, code, subtitle) => ShowBigCode?.Invoke(title, code, subtitle);
        SessionPage.SessionEnded += () => _ = ResultsPage.LoadAsync();
        ActivitiesPage.Changed += () => _ = SessionPage.LoadAsync();
        ProblemsPage.Changed += () => _ = ActivitiesPage.ReloadBankAsync();

        Screen = ShellScreen.Main;
        Page = ConsolePage.Session;
        OnPropertyChanged(nameof(CurrentPage));
        await SessionPage.LoadAsync();
        await Task.WhenAll(SectionsPage.LoadAsync(), ActivitiesPage.LoadAsync(), ProblemsPage.LoadAsync(), ResultsPage.LoadAsync(), InboxPage.LoadAsync());
    }

    [RelayCommand]
    private async Task NavigateAsync(ConsolePage page)
    {
        Page = page;
        // Pages refresh when opened, so changes made elsewhere (a new section, a finished session) show up.
        switch (page)
        {
            case ConsolePage.Session when SessionPage is { IsLive: false }: await SessionPage.LoadAsync(); break;
            case ConsolePage.Sections when SectionsPage is not null: await SectionsPage.LoadAsync(); break;
            case ConsolePage.Results when ResultsPage is not null: await ResultsPage.LoadAsync(); break;
            case ConsolePage.Ai when AiPage is not null: await AiPage.LoadAsync(); break;
            case ConsolePage.Inbox when InboxPage is not null: await InboxPage.LoadAsync(); break;
            case ConsolePage.Updates when UpdatesPage is not null: await UpdatesPage.LoadAsync(); break;
            case ConsolePage.Lab when LabPage is not null: await LabPage.LoadAsync(); break;
            case ConsolePage.Activities when ActivitiesPage is not null: await ActivitiesPage.LoadRubricsAsync(); break;
        }
    }

    [RelayCommand]
    private void ToggleTheme() => Theme.Toggle();

    public void Shutdown() => SessionPage?.Dispose();
}
