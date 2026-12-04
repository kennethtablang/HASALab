using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

public enum SetupStep { Checking, CannotConnect, NeedsSetup, NoTeacher }

/// <summary>
/// First-run setup (§18.1 step 5): reach SQL Server, create or upgrade HasaLabDb (only when the teacher clicks it),
/// import the problem bank, create the first teacher account and name the lab.
/// </summary>
public sealed partial class SetupViewModel(ConsoleHost host) : PageViewModel
{
    /// <summary>Raised when the database is ready and has a teacher, so sign-in can start.</summary>
    public event Action? Completed;

    [ObservableProperty] public partial SetupStep Step { get; set; }
    [ObservableProperty] public partial string Message { get; set; } = "Checking the database…";
    [ObservableProperty] public partial string DatabaseName { get; set; } = "";
    [ObservableProperty] public partial string ServerName { get; set; } = "";
    [ObservableProperty] public partial string ConnectionString { get; set; } = host.Settings.EffectiveConnectionString;

    public bool CanEditConnection => !ConsoleSettings.DatabaseFromEnvironment;

    // First teacher
    [ObservableProperty] public partial string LabName { get; set; } = host.Settings.EffectiveLabName;
    [ObservableProperty] public partial string FullName { get; set; } = "";
    [ObservableProperty] public partial string Username { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string ConfirmPassword { get; set; } = "";

    public async Task CheckAsync()
    {
        Step = SetupStep.Checking;
        Message = "Checking the database…";
        var check = await host.CheckDatabaseAsync();
        DatabaseName = check.DatabaseName;
        ServerName = check.Server;
        Message = check.Message;
        switch (check.State)
        {
            case DatabaseState.Ready: Completed?.Invoke(); break;
            case DatabaseState.CannotConnect: Step = SetupStep.CannotConnect; break;
            case DatabaseState.NeedsSetup: Step = SetupStep.NeedsSetup; break;
            case DatabaseState.NoTeacher: Step = SetupStep.NoTeacher; break;
        }
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        if (CanEditConnection && ConnectionString.Trim() != host.Settings.EffectiveConnectionString)
        {
            host.Settings.ConnectionString = ConnectionString.Trim();
            try { host.Settings.Save(); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Error = "The setting couldn't be saved: " + e.Message; }
        }
        await CheckAsync();
    }

    [RelayCommand]
    private async Task SetUpDatabaseAsync()
    {
        Message = $"Setting up {DatabaseName}… (creating tables and importing the problem bank)";
        if (await RunAsync(async () =>
            {
                var report = await host.SetUpDatabaseAsync();
                Notice = $"Problem bank imported: {report.ProblemsAdded + report.ProblemsUpdated} problems, {report.TopicsAdded + report.TopicsUpdated} topics.";
            }))
        {
            await CheckAsync();
        }
        else
        {
            Message = $"{DatabaseName} couldn't be set up.";
        }
    }

    [RelayCommand]
    private async Task CreateTeacherAsync()
    {
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Username))
        {
            Error = "Enter your full name and a username.";
            return;
        }
        if (PasswordRules.Problem(Password) is { } weak)
        {
            Error = weak;
            return;
        }
        if (Password != ConfirmPassword)
        {
            Error = "The passwords don't match.";
            return;
        }
        if (await RunAsync(async () =>
            {
                await host.RunAsync<AccountService>(a => a.CreateFirstTeacherAsync(Username.Trim(), FullName.Trim(), Password));
                host.Settings.LabName = LabName.Trim() is { Length: > 0 } lab ? lab : null;
                host.Settings.Save();
            }))
        {
            Password = ConfirmPassword = "";
            await CheckAsync();
        }
    }
}
