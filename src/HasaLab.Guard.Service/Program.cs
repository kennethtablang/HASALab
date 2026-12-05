using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using HasaLab.Core.Security;
using HasaLab.Guard;
using HasaLab.Guard.Service;

// HASA Guard (§9): a Windows service (LocalSystem, auto-start) installed with HASA Student on every lab PC.
//   HasaGuard.exe                     run as the service
//   HasaGuard.exe set-secret <text>   store the lab secret (installer LABSECRET=…), admins only
//   HasaGuard.exe restore             put back anything a lockdown left behind, then exit (technicians)
// Settings: data\guard.json next to HasaGuard.exe (StudentPath, HasaFolders, ExtraAllowed, HubTimeoutMinutes). The install
// folder must be one only administrators can change (Program Files); otherwise settings and the lab secret are ignored.

switch (args.FirstOrDefault()?.ToLowerInvariant())
{
    case "set-secret" when args.Length >= 2:
    {
        if (LabSecretText.Decode(string.Join("", args.Skip(1))) is not { } secret)
        {
            Console.Error.WriteLine("That isn't a valid lab secret (copy it from HASA Console's Session page).");
            return 2;
        }
        var options = GuardSettings.Load();
        if (!GuardSettings.DataIsTrusted(out var problem))
        {
            Console.Error.WriteLine($"Not saved: HASA Guard must be installed in a folder only administrators can change ({problem}).");
            return 3;
        }
        GuardSecrets.Save(options.LabSecretPath, secret);
        Console.WriteLine("Lab secret saved. Unlock codes from HASA Console now work on this PC.");
        return 0;
    }
    case "restore":
    {
        var options = GuardSettings.Load();
        var waiting = new PolicyJournal(options.JournalPath, new WindowsRegistry()).Restore();
        Console.WriteLine(waiting == 0 ? "Nothing left to restore." : $"{waiting} setting(s) wait for their user to sign in.");
        return 0;
    }
}

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "HasaGuard");
builder.Services.AddSingleton(GuardSettings.Load());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<GuardWorker>();
builder.Build().Run();
return 0;

namespace HasaLab.Guard.Service
{
    /// <summary>Runs the engine: restore first (§9.3 fail-safe 4), then the pipe for HASA Student and the 1-second fail-safe tick.</summary>
    internal sealed class GuardWorker(GuardOptions options, TimeProvider clock, ILogger<GuardWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            void Log(string message)
            {
                logger.LogInformation("{Message}", message);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(options.LogPath)!);
                    File.AppendAllText(options.LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
                }
                catch (IOException)
                {
                }
            }

            var trusted = GuardSettings.DataIsTrusted(out var problem);
            if (!trusted)
                Log($"WARNING: HASA Guard's folder can be changed by non-administrators ({problem}). Its settings and lab secret are ignored; " +
                    "reinstall it under Program Files.");
            using var engine = new GuardEngine(options, new WindowsRegistry(), new WindowsProcesses(), IsAlive,
                () => trusted ? GuardSecrets.Load(options.LabSecretPath) : null, clock, Log);
            engine.RestorePending();

            // §18.3 lab-wide updates: HASA Student lives in Program Files, so the Guard installs what the teacher pushes.
            var installFolder = Path.GetDirectoryName(options.StudentPath!)!;
            using var downloader = new HttpUpdateDownloader();
            var updates = new UpdateInstaller(new UpdateInstallerOptions
            {
                InstallFolder = installFolder,
                WorkFolder = Path.Combine(GuardOptions.DataFolder, "updates"),
                InstallFolderTrusted = () => trusted && InstallFolderIsTrusted(installFolder, Log),
                StudentRunning = () => Process.GetProcessesByName("HasaStudent").Any(p => { using (p) return !p.HasExited; }),
            }, downloader, new WindowsAppLauncher(Log), () => engine.IsEngaged, clock, Log);
            var server = new GuardPipeServer(engine, options, Log, updates);
            var serving = server.RunAsync(stoppingToken);
            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), clock, stoppingToken);
                    engine.Tick();
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                // Never leave a PC locked because the service stopped.
                engine.Release("HASA Guard stopped");
                await serving.ContinueWith(_ => { });
            }
        }

        /// <summary>
        /// The Guard replaces HASA Student's files and trusts the keys in its folder only if students can't change any of it:
        /// the install folder (and Program Files above it), the lab settings file and HASA Student's DLL.
        /// </summary>
        private static bool InstallFolderIsTrusted(string installFolder, Action<string> log)
        {
            try
            {
                if (FolderSecurity.IsAdminOnly(installFolder, out var problem)
                    && FolderSecurity.IsAdminOnlyFile(Path.Combine(installFolder, UpdateInstaller.LabSettingsFile), out problem)
                    && FolderSecurity.IsAdminOnlyFile(Path.Combine(installFolder, UpdateInstaller.StudentDll), out problem))
                    return true;
                log($"Updates refused: {problem}.");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                log($"Updates refused: {e.Message}.");
            }
            return false;
        }

        private static bool IsAlive(int pid)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    internal static class GuardSettings
    {
        private sealed record FileSettings(string? StudentPath, List<string>? HasaFolders, List<string>? ExtraAllowed, double? HubTimeoutMinutes);

        /// <summary>
        /// The data folder (created admin-only if missing) and the install folder holding it can only be changed by
        /// SYSTEM and administrators. Anything read from an untrusted folder could have been planted by a student.
        /// </summary>
        public static bool DataIsTrusted(out string? problem)
        {
            try
            {
                if (!Directory.Exists(GuardOptions.DataFolder)) FolderSecurity.CreateAdminOnly(GuardOptions.DataFolder);
                return FolderSecurity.IsAdminOnly(GuardOptions.DataFolder, out problem);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                problem = e.Message;
                return false;
            }
        }

        public static GuardOptions Load()
        {
            var options = new GuardOptions();
            var path = Path.Combine(GuardOptions.DataFolder, "guard.json");
            options.JournalPath = Path.Combine(GuardOptions.DataFolder, "restore.json");
            options.LabSecretPath = Path.Combine(GuardOptions.DataFolder, "lab-secret.bin");
            options.LogPath = Path.Combine(GuardOptions.DataFolder, "guard.log");
            var exeFolder = AppContext.BaseDirectory;
            var installFolder = Path.GetFullPath(Path.Combine(exeFolder, ".."));
            options.StudentPath = Path.Combine(installFolder, "HasaStudent.exe");
            options.HasaFolders = [installFolder];   // compilers and the student's programs are allowed as HASA Student's children
            if (!DataIsTrusted(out _)) return options;   // defaults only; GuardWorker logs why
            try
            {
                if (File.Exists(path) && JsonSerializer.Deserialize<FileSettings>(File.ReadAllText(path), GuardProtocol.Json) is { } file)
                {
                    if (!string.IsNullOrWhiteSpace(file.StudentPath)) options.StudentPath = file.StudentPath;
                    if (file.HasaFolders is { Count: > 0 }) options.HasaFolders = file.HasaFolders;
                    options.ExtraAllowed = file.ExtraAllowed ?? [];
                    if (file.HubTimeoutMinutes is > 0 and <= 60) options.HubTimeout = TimeSpan.FromMinutes(file.HubTimeoutMinutes.Value);
                }
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                // Defaults: a broken settings file must not stop the fail-safes.
            }
            return options;
        }
    }

    /// <summary>
    /// The lab secret on a student PC. DPAPI LocalMachine alone doesn't keep it from local users (any process on the PC
    /// can decrypt it), so the file sits in the admin-only data folder and gets an admin-only ACL of its own.
    /// </summary>
    internal static class GuardSecrets
    {
        private static readonly byte[] Entropy = "HASA Guard lab secret v1"u8.ToArray();

        public static void Save(string path, byte[] secret)
        {
            var security = new System.Security.AccessControl.FileSecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            foreach (var sid in new[] { System.Security.Principal.WellKnownSidType.LocalSystemSid, System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid })
                security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(new System.Security.Principal.SecurityIdentifier(sid, null),
                    System.Security.AccessControl.FileSystemRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            var data = ProtectedData.Protect(secret, Entropy, DataProtectionScope.LocalMachine);
            using var file = new FileInfo(path).Create(FileMode.Create, System.Security.AccessControl.FileSystemRights.Write, FileShare.None, 4096,
                FileOptions.None, security);
            file.Write(data);
        }

        public static byte[]? Load(string path)
        {
            try
            {
                return File.Exists(path) ? ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.LocalMachine) : null;
            }
            catch (Exception e) when (e is IOException or CryptographicException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
