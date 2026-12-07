using System.IO;
using System.Text.RegularExpressions;

namespace DevWorkspace;

internal static class BackupFolderDetection
{
    private static readonly Regex BackupName = new(
        @"(?:^|[._ -])(?:backups?|yedek(?:ler)?)(?:$|[._ -])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsBackupFolder(string folder)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(folder)); directory is not null; directory = directory.Parent)
            if (BackupName.IsMatch(directory.Name))
                return true;
        return false;
    }
}
