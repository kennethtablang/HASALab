using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using HasaLab.Teacher.Services;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Teacher.ViewModels;

/// <summary>FR-T-01: teacher sign-in (same accounts, lockout and password rules as the Hub), and a forced password change.</summary>
public sealed partial class SignInViewModel(ConsoleHost host) : PageViewModel
{
    public event Action<TeacherContext>? SignedIn;

    [ObservableProperty] public partial string Username { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";

    /// <summary>The account must choose a new password before continuing (§3.3).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowSignInForm))] public partial bool MustChangePassword { get; set; }

    /// <summary>A co-instructor creating their account with a Teacher Invite Code (§3.2).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowSignInForm))] public partial bool IsRegistering { get; set; }

    public bool ShowSignInForm => !MustChangePassword && !IsRegistering;

    [ObservableProperty] public partial string InviteCode { get; set; } = "";
    [ObservableProperty] public partial string FullName { get; set; } = "";
    [ObservableProperty] public partial string NewUsername { get; set; } = "";
    [ObservableProperty] public partial string RegisterPassword { get; set; } = "";
    [ObservableProperty] public partial string RegisterConfirm { get; set; } = "";
    [ObservableProperty] public partial string NewPassword { get; set; } = "";
    [ObservableProperty] public partial string ConfirmPassword { get; set; } = "";

    public string LabName => host.Settings.EffectiveLabName;

    private TeacherContext? _pending;

    [RelayCommand]
    private async Task SignInAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrEmpty(Password))
        {
            Error = "Enter your username and password.";
            return;
        }
        LoginResponse? login = null;
        if (!await RunAsync(async () =>
                login = await host.RunAsync<AccountService, LoginResponse>(a => a.LoginAsync(new LoginRequest(Username.Trim(), Password, Environment.MachineName)))))
            return;
        if (login!.Role != UserRole.Teacher)
        {
            Error = "This is a student account. Students sign in on HASA Student.";
            return;
        }

        var teacher = await host.RunAsync<HasaLabDbContext, TeacherContext?>(db => db.Teachers
            .Where(t => t.User.Username == login.Username)
            .Select(t => new TeacherContext(t.TeacherId, t.UserId, t.FullName, t.User.Username))
            .SingleOrDefaultAsync());
        if (teacher is null)
        {
            Error = "This account has no teacher profile.";
            return;
        }
        if (login.MustChangePassword)
        {
            _pending = teacher;
            MustChangePassword = true;
            Notice = "Choose a new password to continue.";
            return;
        }
        Finish(teacher);
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (_pending is null) return;
        if (PasswordRules.Problem(NewPassword) is { } weak)
        {
            Error = weak;
            return;
        }
        if (NewPassword != ConfirmPassword)
        {
            Error = "The passwords don't match.";
            return;
        }
        if (await RunAsync(() => host.RunAsync<AccountService>(a => a.ChangePasswordAsync(_pending.UserId, new ChangePasswordRequest(Password, NewPassword)))))
            Finish(_pending);
    }

    [RelayCommand]
    private void ShowRegister()
    {
        Error = Notice = null;
        IsRegistering = true;
    }

    [RelayCommand]
    private void ShowSignIn()
    {
        Error = Notice = null;
        IsRegistering = false;
        RegisterPassword = RegisterConfirm = "";
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (string.IsNullOrWhiteSpace(InviteCode) || string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(NewUsername))
        {
            Error = "Enter the invite code, your full name and a username.";
            return;
        }
        if (PasswordRules.Problem(RegisterPassword) is { } weak)
        {
            Error = weak;
            return;
        }
        if (RegisterPassword != RegisterConfirm)
        {
            Error = "The passwords don't match.";
            return;
        }
        Core.Entities.Teacher? created = null;
        var username = NewUsername.Trim();
        if (!await RunAsync(async () => created = await host.RunAsync<AccountService, Core.Entities.Teacher>(a =>
                a.RegisterTeacherAsync(InviteCode, username, FullName.Trim(), RegisterPassword))))
            return;
        IsRegistering = false;
        InviteCode = FullName = NewUsername = RegisterPassword = RegisterConfirm = "";
        Finish(new TeacherContext(created!.TeacherId, created.UserId, created.FullName, username));
    }

    [RelayCommand]
    private void Cancel()
    {
        _pending = null;
        MustChangePassword = false;
        Password = NewPassword = ConfirmPassword = "";
        Notice = Error = null;
    }

    private void Finish(TeacherContext teacher)
    {
        _pending = null;
        MustChangePassword = false;
        Password = NewPassword = ConfirmPassword = "";
        Error = Notice = null;
        SignedIn?.Invoke(teacher);
    }
}
