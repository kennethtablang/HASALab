using System.Windows;
using HasaLab.Core.Enums;
using HasaLab.Judge;
using HasaLab.Judge.Runners;
using HasaLab.Judge.Toolchains;
using HasaLab.Student.Models;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;

namespace HasaLab.Student;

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

        var workspace = new WorkspaceViewModel(engine, theme, DemoProblems.SumOfEvenNumbers);
        var window = new MainWindow(theme) { DataContext = workspace };
        MainWindow = window;
        window.Show();

        _ = StartBackgroundChecksAsync(engine, toolchains, workspace);
    }

    /// <summary>
    /// §4.1 rule 3: verify the toolchain hashes so a swapped python.exe is noticed, and warm up Roslyn
    /// so the first C# Run is fast. Both run off the UI thread.
    /// </summary>
    private static async Task StartBackgroundChecksAsync(JudgeEngine engine, ToolchainLocator toolchains, WorkspaceViewModel vm)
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
