using CommunityToolkit.Mvvm.ComponentModel;
using HasaLab.Hub.Accounts;
using Microsoft.Data.SqlClient;

namespace HasaLab.Teacher.ViewModels;

/// <summary>The signed-in teacher.</summary>
public sealed record TeacherContext(int TeacherId, int UserId, string FullName, string Username);

/// <summary>Busy flag, error and notice handling shared by every screen of HASA Console.</summary>
public abstract partial class PageViewModel : ObservableObject
{
    [ObservableProperty] public partial bool IsBusy { get; set; }

    /// <summary>A message for the teacher (refusals from the Hub, database problems).</summary>
    [ObservableProperty] public partial string? Error { get; set; }

    /// <summary>A short confirmation ("Saved.", "12 students added.").</summary>
    [ObservableProperty] public partial string? Notice { get; set; }

    /// <summary>Runs <paramref name="action"/>, showing refusals as <see cref="Error"/> instead of crashing.</summary>
    protected async Task<bool> RunAsync(Func<Task> action, bool busy = true)
    {
        Error = null;
        if (busy) IsBusy = true;
        try
        {
            await action();
            return true;
        }
        catch (AccountException e)
        {
            Error = e.Message;
        }
        catch (SqlException e)
        {
            Error = "The database couldn't be reached: " + e.Message;
        }
        catch (Exception e) when (e is InvalidOperationException or System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or TimeoutException)
        {
            Error = e.Message;
        }
        finally
        {
            if (busy) IsBusy = false;
        }
        Notice = null;
        return false;
    }
}
