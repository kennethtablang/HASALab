using System.Security.AccessControl;
using System.Security.Principal;

namespace HasaLab.Guard;

/// <summary>
/// HASA Guard runs as LocalSystem and acts on what its data folder holds (settings, the restore journal, the lab
/// secret), so that folder must be one only SYSTEM and administrators can change. Otherwise a student could plant a
/// file there and have the service act on it. The Guard keeps its data inside its own install folder (under
/// Program Files) and checks the folder before trusting anything in it.
/// </summary>
public static class FolderSecurity
{
    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier TrustedInstaller = new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
    private static readonly SecurityIdentifier CreatorOwner = new(WellKnownSidType.CreatorOwnerSid, null);

    private const FileSystemRights Changes = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteExtendedAttributes
        | FileSystemRights.WriteAttributes | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.Delete
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private static bool Trusted(IdentityReference? identity) =>
        identity is SecurityIdentifier sid && (sid == System || sid == Administrators || sid == TrustedInstaller || sid == CreatorOwner);

    /// <summary>
    /// Whether the folder (which must exist) and the folder holding it can only be changed by SYSTEM, administrators and
    /// TrustedInstaller: trusted owners, no write, delete or permission rights for anyone else, and no junction or link.
    /// </summary>
    public static bool IsAdminOnly(string folder, out string? problem)
    {
        problem = null;
        var info = new DirectoryInfo(folder);
        foreach (var dir in new[] { info, info.Parent }.OfType<DirectoryInfo>())
        {
            if (!dir.Exists) { problem = $"{dir.FullName} doesn't exist"; return false; }
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) { problem = $"{dir.FullName} is a link"; return false; }
            if (!OnlyTrustedCanChange(dir.GetAccessControl(), dir.FullName, out problem)) return false;
        }
        return true;
    }

    /// <summary>
    /// Whether a file only SYSTEM, administrators and TrustedInstaller can change (a file in an admin-only folder can
    /// still carry its own rule letting users write it). A missing file passes: there is nothing to trust.
    /// </summary>
    public static bool IsAdminOnlyFile(string path, out string? problem)
    {
        problem = null;
        var file = new FileInfo(path);
        if (!file.Exists) return true;
        if (file.Attributes.HasFlag(FileAttributes.ReparsePoint)) { problem = $"{file.FullName} is a link"; return false; }
        return OnlyTrustedCanChange(file.GetAccessControl(), file.FullName, out problem);
    }

    private static bool OnlyTrustedCanChange(FileSystemSecurity security, string name, out string? problem)
    {
        problem = null;
        if (!Trusted(security.GetOwner(typeof(SecurityIdentifier)))) { problem = $"{name} is owned by someone else"; return false; }
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow || Trusted(rule.IdentityReference)) continue;
            if ((rule.FileSystemRights & Changes) != 0)
            {
                problem = $"{rule.IdentityReference} can change {name}";
                return false;
            }
        }
        return true;
    }

    /// <summary>Creates the folder readable and writable by SYSTEM and administrators only (nothing inherited).</summary>
    public static void CreateAdminOnly(string folder)
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { System, Administrators })
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        if (!Directory.Exists(folder)) new DirectoryInfo(folder).Create(security);
        else new DirectoryInfo(folder).SetAccessControl(security);
    }
}
