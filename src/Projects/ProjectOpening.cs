using System.Diagnostics;
using System.IO;

namespace DevWorkspace;

internal static class ProjectOpening
{
    internal static string TargetPath(ProjectEntry project) =>
        VisualStudioInstallations.Supports(project.EntryFile) ? project.EntryFile! : project.Folder;

    internal static ProcessStartInfo EditorStartInfo(string executable, string folder)
    {
        folder = Path.GetFullPath(folder);
        var info = new ProcessStartInfo(executable) { UseShellExecute = true, WorkingDirectory = folder };
        info.ArgumentList.Add("--new-window");
        info.ArgumentList.Add(folder);
        return info;
    }
}
