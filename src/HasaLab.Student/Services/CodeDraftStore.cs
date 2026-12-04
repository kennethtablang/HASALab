using System.IO;
using System.Security.Cryptography;
using System.Text;
using HasaLab.Core.Enums;

namespace HasaLab.Student.Services;

/// <summary>
/// FR-S-11 / NFR-05: the student's code is autosaved locally and restored after the app or PC restarts.
/// One file per problem and language under <c>%LOCALAPPDATA%\HasaLab\drafts</c>, encrypted with Windows DPAPI for
/// the signed-in Windows user, so another account on a shared lab PC can't read it. Writes go to a temporary file
/// first and then replace the old draft, so a crash mid-save never leaves a half-written file.
/// </summary>
public sealed class CodeDraftStore(string? directory = null)
{
    private static readonly byte[] Entropy = "HASA Lab code draft v1"u8.ToArray();

    public string Directory { get; } = directory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "drafts");

    private string PathFor(int problemId, LanguageId language) =>
        Path.Combine(Directory, $"{problemId}-{language.ToString().ToLowerInvariant()}.draft");

    /// <summary>The saved code, or null if there is none or it can't be read (another user's, or damaged).</summary>
    public string? Load(int problemId, LanguageId language)
    {
        try
        {
            var path = PathFor(problemId, language);
            if (!File.Exists(path)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Saves the code; returns false if it couldn't be written (the workspace keeps working).</summary>
    public bool Save(int problemId, LanguageId language, string code)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var path = PathFor(problemId, language);
            var temp = path + ".tmp";
            var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(code), Entropy, DataProtectionScope.CurrentUser);
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>The language of the problem's most recently saved draft, so a reopened problem shows the student's work.</summary>
    public LanguageId? LastEditedLanguage(int problemId)
    {
        try
        {
            if (!System.IO.Directory.Exists(Directory)) return null;
            return System.IO.Directory.EnumerateFiles(Directory, $"{problemId}-*.draft")
                .Select(path => (Path: path, Name: Path.GetFileNameWithoutExtension(path)[(problemId.ToString().Length + 1)..]))
                .Select(f => (f.Path, Ok: Enum.TryParse<LanguageId>(f.Name, ignoreCase: true, out var id), Id: id))
                .Where(f => f.Ok)
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f.Path))
                .Select(f => (LanguageId?)f.Id)
                .FirstOrDefault();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Delete(int problemId, LanguageId language)
    {
        try
        {
            File.Delete(PathFor(problemId, language));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
