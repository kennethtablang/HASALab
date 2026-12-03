using System.ComponentModel;
using System.Diagnostics;
using static HasaLab.Judge.Sandbox.NativeMethods;

namespace HasaLab.Judge.Sandbox;

/// <summary>Limits applied to a Windows Job Object (§13.5).</summary>
public sealed record JobLimits
{
    /// <summary>Per-process user-mode CPU time limit. Null = unlimited.</summary>
    public int? CpuTimeLimitMs { get; init; }
    /// <summary>Per-process committed memory cap. Null = unlimited.</summary>
    public long? MemoryLimitBytes { get; init; }
    /// <summary>JOB_OBJECT_LIMIT_ACTIVE_PROCESS = 1: the student program cannot spawn processes.
    /// Only for the run step; compilers such as gcc need child processes.</summary>
    public bool SingleProcess { get; init; }
    /// <summary>Desktop, handle, clipboard and exit-Windows UI restrictions.</summary>
    public bool RestrictUi { get; init; }
}

/// <summary>
/// A Windows Job Object. Every process assigned to it dies when it is disposed
/// (JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE), so a runaway program can never outlive its run.
/// </summary>
public sealed unsafe class JobObject : IDisposable
{
    private readonly SafeJobHandle _handle;

    public JobObject(JobLimits limits)
    {
        _handle = CreateJobObject(0, null);
        if (_handle.IsInvalid) throw new Win32Exception();

        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        info.BasicLimitInformation.LimitFlags =
            JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE |
            JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION;   // no "has stopped working" dialog hanging the run

        if (limits.CpuTimeLimitMs is { } cpu)
        {
            info.BasicLimitInformation.LimitFlags |= JOB_OBJECT_LIMIT_PROCESS_TIME;
            info.BasicLimitInformation.PerProcessUserTimeLimit = cpu * 10_000L;
        }
        if (limits.MemoryLimitBytes is { } mem)
        {
            info.BasicLimitInformation.LimitFlags |= JOB_OBJECT_LIMIT_PROCESS_MEMORY;
            info.ProcessMemoryLimit = (nuint)mem;
        }
        if (limits.SingleProcess)
        {
            info.BasicLimitInformation.LimitFlags |= JOB_OBJECT_LIMIT_ACTIVE_PROCESS;
            info.BasicLimitInformation.ActiveProcessLimit = 1;
        }

        if (!SetInformationJobObject(_handle, JobObjectExtendedLimitInformation, &info, (uint)sizeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)))
            throw new Win32Exception();

        if (limits.RestrictUi)
        {
            var ui = new JOBOBJECT_BASIC_UI_RESTRICTIONS
            {
                UIRestrictionsClass =
                    JOB_OBJECT_UILIMIT_DESKTOP | JOB_OBJECT_UILIMIT_HANDLES |
                    JOB_OBJECT_UILIMIT_READCLIPBOARD | JOB_OBJECT_UILIMIT_WRITECLIPBOARD |
                    JOB_OBJECT_UILIMIT_EXITWINDOWS | JOB_OBJECT_UILIMIT_SYSTEMPARAMETERS |
                    JOB_OBJECT_UILIMIT_DISPLAYSETTINGS | JOB_OBJECT_UILIMIT_GLOBALATOMS,
            };
            if (!SetInformationJobObject(_handle, JobObjectBasicUIRestrictions, &ui, (uint)sizeof(JOBOBJECT_BASIC_UI_RESTRICTIONS)))
                throw new Win32Exception();
        }
    }

    public void Assign(Process process)
    {
        if (!AssignProcessToJobObject(_handle, process.SafeHandle)) throw new Win32Exception();
    }

    /// <summary>Kills every process in the job.</summary>
    public void Terminate(uint exitCode = 1)
    {
        if (!_handle.IsClosed) TerminateJobObject(_handle, exitCode);
    }

    /// <summary>Total user-mode CPU time consumed by all processes in the job.</summary>
    public long UserCpuTimeMs
    {
        get
        {
            JOBOBJECT_BASIC_ACCOUNTING_INFORMATION acct;
            return QueryInformationJobObject(_handle, JobObjectBasicAccountingInformation, &acct, (uint)sizeof(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION), null)
                ? acct.TotalUserTime / 10_000
                : 0;
        }
    }

    /// <summary>Highest committed memory of any single process in the job.</summary>
    public long PeakProcessMemoryBytes
    {
        get
        {
            JOBOBJECT_EXTENDED_LIMIT_INFORMATION info;
            return QueryInformationJobObject(_handle, JobObjectExtendedLimitInformation, &info, (uint)sizeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION), null)
                ? (long)info.PeakProcessMemoryUsed
                : 0;
        }
    }

    public void Dispose() => _handle.Dispose();
}
