namespace HasaLab.Protocol;

/// <summary>§18.3: HASA Console serves the lab's update feed at <c>http://{hub}:5080/update/</c>.</summary>
public static class LabUpdateRoutes
{
    public const string Feed = "update/";
}

/// <summary>
/// Pushed to HASA Student PCs that aren't in a session when the teacher sends an update lab-wide (Phase 12). The PC
/// installs it from the Hub's feed through HASA Guard, which checks the publisher's signature itself.
/// </summary>
public sealed record UpdateNotice(string Version);
