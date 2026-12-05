using System.Windows;
using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Judge;
using HasaLab.Judge.Runners;
using HasaLab.Judge.Toolchains;
using HasaLab.Mentor;
using HasaLab.Student.Models;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;

namespace HasaLab.Student;

/// <summary>The pointer's screen position, to tell real mouse movement from WPF's synthetic moves.</summary>
internal static class NativeInput
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    public static bool PointerMoved(ref POINT last)
    {
        if (!GetCursorPos(out var now) || (now.X == last.X && now.Y == last.Y)) return false;
        last = now;
        return true;
    }
}

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var toolchains = ToolchainLocator.Load();
        var options = new JudgeOptions();
        var engine = new JudgeEngine(new RunnerFactory(toolchains, options), options);

        var theme = new ThemeService();
        theme.Initialize();

        var settings = StudentSettings.Load();
        var mentor = new MentorRouter(settings.Mentor);
        var progress = new ProgressStore();
        var drafts = new CodeDraftStore();
        var (problems, curriculum, contentLabel, contentWarning) = LoadProblems();

        var updates = new UpdateService(() => StudentSettings.Load().UpdateFeed);
        var about = new AboutViewModel(updates, settings, engine, mentor, contentLabel);
        var list = new ProblemListViewModel(problems, curriculum, progress);

        // HASA Hub (§15): found on the LAN at start; the sign-in token stays in memory only (§3.3).
        var hub = new HubClient(Environment.MachineName, UpdateService.CurrentVersionText);
        var account = new AccountViewModel(hub, () => StudentSettings.Load().HubAddress);
        var shell = new ShellViewModel(engine, theme, mentor, progress, drafts, list, about, account, problems[0])
        {
            Warning = contentWarning,
            IsProblemListOpen = curriculum is not null,
            Lockdown = new LockdownViewModel(account, StudentSettings.MachineLockdown()),
        };

        var window = new MainWindow(theme) { DataContext = shell };
        about.ShutdownRequested += () => window.Close();

        // §18.3 lab-wide updates: the teacher's push, installed by HASA Guard on lab PCs (Program Files), never in a session.
        about.HubFeed = () => account.HubUpdateFeed;
        about.InstallThroughGuard = feed => shell.Lockdown!.RequestUpdateInstallAsync(feed);
        shell.Lockdown!.UpdateEvent += about.OnGuardUpdateEvent;
        account.UpdatePushed += notice => _ = about.InstallPushedAsync(notice);
        // Autosave (FR-S-11): every 5 s, and once more as the window closes (including before an update installs).
        var autosave = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        autosave.Tick += (_, _) => shell.SaveAllDrafts();
        autosave.Start();
        window.Closing += (_, _) => shell.SaveAllDrafts();
        window.Closed += (_, _) => _ = hub.DisposeAsync().AsTask();
        hub.ActiveProblem = () => shell.IsInSession ? shell.Workspace.Problem.Id : null;

        // §3.3 idle sign-out: any key, click or mouse move counts as activity.
        // A key, a click, or the pointer actually moving counts as activity. WPF also sends synthetic mouse moves when the
        // content under a still pointer changes (the countdown ticks every second); those must not keep the PC "active".
        var lastPointer = new NativeInput.POINT();
        System.Windows.Input.InputManager.Current.PreProcessInput += (_, args) =>
        {
            var active = args.StagingItem.Input switch
            {
                System.Windows.Input.KeyboardEventArgs or System.Windows.Input.MouseButtonEventArgs or System.Windows.Input.MouseWheelEventArgs => true,
                System.Windows.Input.MouseEventArgs => NativeInput.PointerMoved(ref lastPointer),
                _ => false,
            };
            if (!active) return;
            account.NoteActivity();
            shell.NoteInput();   // §10.1 idle shield
        };
        var accountClock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        accountClock.Tick += async (_, _) => await account.TickAsync(DateTime.UtcNow);
        accountClock.Start();

        MainWindow = window;
        window.Show();
        _ = account.StartAsync();

        about.StartAutoCheck();
        _ = StartBackgroundChecksAsync(engine, toolchains, shell);
    }

    /// <summary>
    /// The practice problem bank (<c>content/</c>, found via HASA_CONTENT or next to the app). Students get
    /// statements, samples, starters and harnesses; reference solutions and hidden tests are dropped here.
    /// </summary>
    private static (IReadOnlyList<ProblemModel> Problems, Curriculum? Curriculum, string Label, string? Warning) LoadProblems()
    {
        var root = ProblemBank.FindRoot();
        if (root is null)
            return ([DemoProblems.SumOfEvenNumbers], null, "Problem bank not found (demo problem only)",
                "The practice problem bank wasn't found, so only a demo problem is available. Reinstall HASA Lab or set HASA_CONTENT.");
        try
        {
            var bank = ProblemBank.Load(root);
            if (bank.Problems.Count == 0)
                return ([DemoProblems.SumOfEvenNumbers], bank.Curriculum, "Problem bank is empty", null);
            return (bank.Problems.Select(p => ProblemModel.FromPackage(p, bank.Curriculum)).ToList(), bank.Curriculum,
                $"{bank.Problems.Count} practice problems · {bank.Curriculum.Topics.Count} topics", null);
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return ([DemoProblems.SumOfEvenNumbers], null, "Problem bank couldn't be read",
                $"The practice problem bank couldn't be read ({ex.Message}). Only a demo problem is available.");
        }
    }

    /// <summary>
    /// §4.1 rule 3: verify the toolchain hashes so a swapped python.exe is noticed, and warm up Roslyn
    /// so the first C# Run is fast. Both run off the UI thread.
    /// </summary>
    private static async Task StartBackgroundChecksAsync(JudgeEngine engine, ToolchainLocator toolchains, ShellViewModel vm)
    {
        if (!engine.Runners.AvailableLanguages.Any())
        {
            vm.Warning = "No built-in compilers were found. Run tools\\Get-Toolchains.ps1, or reinstall HASA Lab.";
            return;
        }

        var tampered = await Task.Run(toolchains.VerifyIntegrity);
        if (tampered.Count > 0)
            vm.Warning = $"Toolchain integrity check failed for {string.Join(", ", tampered.Select(System.IO.Path.GetFileName))}. Tell your instructor.";

        if (engine.Runners.Get(LanguageId.CSharp) is CSharpRoslynRunner cs && cs.IsAvailable)
            await cs.WarmUpAsync();
    }
}
