using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DevWorkspace;

internal static class GeneratedProjectDetection
{
    private static readonly Regex DependencyFolder = new(
        @"\Adeps(?:_ssr)?(?<temporary>_temp_[0-9a-f]{8,})?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex CacheFolder = new(
        @"(?:\A|[._-])cache(?:\z|[._-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> SourceFolders = new(StringComparer.OrdinalIgnoreCase)
        { "src", "source", "app", "pages", "lib" };
    private static readonly HashSet<string> SourceFiles = new(StringComparer.OrdinalIgnoreCase)
        { "index.html", "index.js", "index.ts", "index.tsx", "index.jsx", "main.js", "main.ts", "server.js", "server.ts" };

    internal static bool IsGeneratedJavaScriptPackage(string folder, FileInfo[] files, DirectoryInfo[] directories)
    {
        Match match = DependencyFolder.Match(Path.GetFileName(folder));
        if (!match.Success || directories.Any(directory => SourceFolders.Contains(directory.Name)) ||
            files.Any(file => SourceFiles.Contains(file.Name)) ||
            files.Any(file => !ProjectDetection.IsJavaScript(file.FullName) && WorkspaceScanner.IsProjectFile(file.FullName)))
            return false;

        var manifest = files.FirstOrDefault(file => ProjectDetection.IsJavaScript(file.FullName));
        if (manifest is null)
            return false;
        try
        {
            if (manifest.Length > 1_000_000) return false;
            using var package = JsonDocument.Parse(File.ReadAllText(manifest.FullName));
            var root = package.RootElement;
            // Optimizer output only declares the module format. Any real package metadata is preserved.
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 1 ||
                !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() != "module")
                return false;

            var metadata = files.FirstOrDefault(file => file.Name.Equals("_metadata.json", StringComparison.OrdinalIgnoreCase));
            if (metadata is not null)
            {
                if (metadata.Length > 4_000_000) return false;
                using var document = JsonDocument.Parse(File.ReadAllText(metadata.FullName));
                var data = document.RootElement;
                return data.ValueKind == JsonValueKind.Object &&
                    data.TryGetProperty("hash", out var hash) && hash.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(hash.GetString()) &&
                    data.TryGetProperty("optimized", out var optimized) && optimized.ValueKind == JsonValueKind.Object &&
                    data.TryGetProperty("chunks", out var chunks) && chunks.ValueKind == JsonValueKind.Object;
            }

            // Interrupted optimizer runs may leave only a manifest, with no metadata yet.
            // Require both the optimizer's temporary name and a cache parent in that case.
            string parent = Path.GetFileName(Path.GetDirectoryName(folder)) ?? "";
            return match.Groups["temporary"].Success &&
                (parent.Equals(".vite", StringComparison.OrdinalIgnoreCase) || CacheFolder.IsMatch(parent)) &&
                files.All(file => file == manifest || file.Extension.ToLowerInvariant() is ".js" or ".mjs" or ".cjs" or ".map");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unreadable or unfamiliar packages must remain visible.
            return false;
        }
    }
}
