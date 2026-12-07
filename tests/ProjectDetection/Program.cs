using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Collections;

// Exercise the actual scanner without exposing application internals as public API.
var assembly = Assembly.Load("DevWorkspace");
Type Type(string name) => assembly.GetType("DevWorkspace." + name, throwOnError: true)!;
object? Property(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value);
var root = Path.Combine(Path.GetTempPath(), "DevWorkspace-detection-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    void Write(string path, string text)
    {
        path = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    Write("Projects/Controls/Controls.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
    Write("Projects/Controls/Reporting/Hosting/package.json", """{"private":true,"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Controls/Other/Assets/package.json", """{"private":true,"devDependencies":{"some-assets":"1.0.0"}}""");
    Write("Projects/Controls/Apps/Standalone/package.json", """{"private":true,"scripts":{"start":"vite"},"dependencies":{"vite":"1.0.0"}}""");
    Write("Projects/Controls/Apps/Source/package.json", """{"private":true,"dependencies":{"react":"1.0.0"}}""");
    Write("Projects/Controls/Apps/Source/src/index.js", "");
    Write("Projects/Controls/Public/package.json", """{"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Controls/Workspace/package.json", """{"private":true,"workspaces":[],"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Controls/Broken/package.json", "{");
    Write("Projects/Controls/IndependentRepo/.git/HEAD", "ref: refs/heads/main");
    Write("Projects/Controls/IndependentRepo/package.json", """{"private":true,"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Explicit/Explicit.csproj", """
        <Project><PropertyGroup><SpaRoot>Deep/Client/</SpaRoot></PropertyGroup></Project>
        """);
    Write("Projects/Explicit/Deep/Client/package.json", """{"scripts":{"build":"vite build"}}""");
    Write("Projects/Exec/Exec.vbproj", """
        <Project><Target Name="BuildClient"><Exec Command="pnpm install" WorkingDirectory="$(MSBuildProjectDirectory)/Deep/Client/" /></Target></Project>
        """);
    Write("Projects/Exec/Deep/Client/package.json", """{"scripts":{"build":"vite build"}}""");
    Write("Projects/ModelAmiral/ModelAmiral.slnx", """
        <Solution><Project Path="Center/Center.csproj" /><Project Path="LicenseService/LicenseService.csproj" /></Solution>
        """);
    foreach (string host in new[] { "Center", "LicenseService" })
    {
        Write($"Projects/ModelAmiral/{host}/{host}.csproj", """
            <Project Sdk="Microsoft.NET.Sdk.Web"><Target Name="BuildClient" BeforeTargets="PrepareForBuild">
              <Exec WorkingDirectory="ClientApp" Command="node &quot;$(MSBuildProjectDirectory)/../Build/Run-ClientBuild.mjs&quot; build" />
            </Target></Project>
            """);
        Write($"Projects/ModelAmiral/{host}/ClientApp/package.json", """{"private":true,"scripts":{"build":"vite build --outDir ../wwwroot"},"dependencies":{"react":"19.2.0"}}""");
        Write($"Projects/ModelAmiral/{host}/ClientApp/src/index.js", "");
    }
    Write("Projects/NodeExe/NodeExe.csproj", """
        <Project><Target Name="BuildClient"><Exec Command="node.exe build.js" WorkingDirectory="ClientApp" /></Target></Project>
        """);
    Write("Projects/NodeExe/ClientApp/package.json", """{"scripts":{"build":"vite build"}}""");
    Write("Projects/NodeExe/Independent/package.json", """{"scripts":{"build":"vite build"}}""");
    Write("Projects/NoOwner/Assets/package.json", """{"private":true,"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Controls/Preferred/package.json", """{"private":true,"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Product/Production.csproj", "<Project />");
    Write("Projects/Product/tests/ConsoleRunner/Runner.csproj", "<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>");
    Write("Projects/Product/__tests__/Client/package.json", "{\"scripts\":{\"start\":\"vite\"}}");
    Write("Projects/Named/Product.Tests.csproj", "<Project />");
    Write("Projects/Flagged/Checks.csproj", "<Project><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");
    Write("Projects/Sdk/Checks.csproj", "<Project><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" /></ItemGroup></Project>");
    Write("Projects/Framework/Checks.csproj", "<Project><ItemGroup><PackageReference Include=\"xunit\" /></ItemGroup></Project>");
    Write("Projects/Latest/Latest.csproj", "<Project />");
    Write("Projects/Contests/Contests.csproj", "<Project />");
    Write("LinkedChecks/Checks.csproj", "<Project><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");
    Write("OnlyChecks/Checks.csproj", "<Project><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");
    Write("OnlyChecks/Applications.slnx", "<Solution><Project Path=\"Checks.csproj\" /></Solution>");

    const string optimizerManifest = """{"type":"module"}""";
    const string optimizerMetadata = """{"hash":"cache-hash","optimized":{},"chunks":{}}""";
    void Cache(string path, bool metadata = true, string manifest = optimizerManifest)
    {
        Write(path + "/package.json", manifest);
        if (metadata) Write(path + "/_metadata.json", optimizerMetadata);
    }
    Cache("Projects/Web/work/debug-cache/deps");
    Cache("Projects/Web/work/design-cache/deps");
    Cache("Projects/Web/.vite/deps_ssr");
    Cache("Projects/Web/work/debug-cache/deps_temp_a1b2c3d4", metadata: false);
    Cache("Projects/Web/.vite/deps_temp_1234abcd", metadata: false);
    Cache("Projects/Web/work/cache/deps/ChildCache/deps");
    Cache("Projects/Web/work/cache/deps");
    Write("Projects/Web/work/cache/deps/RealChild/package.json", """{"name":"real-child","scripts":{"start":"vite"}}""");
    Cache("Projects/Web/work/no-metadata-cache/deps", metadata: false);
    Cache("Projects/Web/work/unknown/deps_temp_a1b2c3d4", metadata: false);
    Cache("Projects/Web/work/broken-cache/deps");
    Write("Projects/Web/work/broken-cache/deps/_metadata.json", "{");
    Cache("Projects/Web/work/unfamiliar-cache/deps");
    Write("Projects/Web/work/unfamiliar-cache/deps/_metadata.json", """{"hash":"cache-hash","optimized":[]}""");
    Cache("Projects/Web/work/named-cache/deps", manifest: """{"type":"module","name":"real-package"}""");
    Cache("Projects/Web/work/script-cache/deps", manifest: """{"type":"module","scripts":{"build":"vite build"}}""");
    Cache("Projects/Web/work/library-cache/deps", manifest: """{"type":"module","exports":"./bundle.js"}""");
    Cache("Projects/Web/work/workspace-cache/deps", manifest: """{"type":"module","workspaces":["packages/*"]}""");
    Cache("Projects/Web/work/source-cache/deps");
    Write("Projects/Web/work/source-cache/deps/Src/client.js", "");
    Cache("Projects/Web/work/entry-cache/deps");
    Write("Projects/Web/work/entry-cache/deps/index.js", "");
    Cache("Projects/Web/work/mixed-cache/deps");
    Write("Projects/Web/work/mixed-cache/deps/pubspec.yaml", "name: real_application");
    Cache("Projects/Web/work/independent-cache/deps");
    Write("Projects/Web/work/independent-cache/deps/.git/HEAD", "ref: refs/heads/main");
    Cache("Projects/Web/work/worktree-cache/deps");
    Write("Projects/Web/work/worktree-cache/deps/.git", "gitdir: missing-worktree-metadata");
    Cache("Projects/Web/work/linked-cache/deps");
    Cache("Projects/Web/work/file-linked-cache/deps");
    Cache("Projects/Web/work/preferred-cache/deps");
    Cache("Projects/Web/work/described-cache/deps");
    Cache("RootCache/deps");
    Write("Projects/Web/work/real-app/package.json", """{"scripts":{"start":"vite"}}""");

    Write("Projects/Shared/.git/HEAD", "ref: refs/heads/main");
    Write("Projects/Shared/package.json", """{"scripts":{"dev":"vite"}}""");
    Write("Projects/Shared/Marketing/package.json", """{"scripts":{"build":"vite build"}}""");
    Write("Projects/Shared/Server/Server.csproj", "<Project />");
    Write("Projects/Shared/Server/Assets/package.json", """{"private":true,"dependencies":{"jquery":"3.7.1"}}""");
    Write("Projects/Shared/Independent/.git/HEAD", "ref: refs/heads/main");
    Write("Projects/Shared/Independent/package.json", "{}");
    Write("Projects/Shared/Worktree/.git", "gitdir: missing-worktree-metadata");
    Write("Projects/Shared/Worktree/package.json", "{}");
    Write("Projects/RepositoryOnly/.git/HEAD", "ref: refs/heads/main");
    Write("Projects/RepositoryOnly/Api/package.json", "{}");
    Write("Projects/RepositoryOnly/Client/package.json", "{}");
    Write("Projects/BackupManager/package.json", "{}");
    string[] backupFolders = ["Projects/Shared/Marketing/work/seo-backups/2026-12-02-search-console",
        "Projects/Shared/backups/Copy", "Projects/Shared/Backup/Copy", "Projects/Shared/Yedek/Copy",
        "Projects/Shared/YEDEKLER/Copy", "Projects/Shared/release-backup/Copy", "Projects/Shared/backup-2026-12-02/Copy",
        "Projects/Shared/.backups/Copy", "Projects/Shared/linked-backups/Copy",
        "Projects/Shared/file-backups/Copy", "Backups/Standalone"];
    foreach (string backup in backupFolders)
    {
        Write(backup + "/package.json", """{"scripts":{"build":"vite build"}}""");
        // Copied Git metadata must not turn a backup into an independent project.
        Write(backup + "/.git/HEAD", "ref: refs/heads/main");
    }

    var configJson = JsonSerializer.Serialize(new
    {
        SchemaVersion = 1, Name = "Tests", Folders = new[] { "Projects" }, ScanExclusions = Array.Empty<string>(),
        LinkedProjects = new[] { Path.Combine(root, "LinkedChecks"), Path.Combine(root, "Projects/Flagged/Checks.csproj"), Path.Combine(root, "OnlyChecks/Applications.slnx"),
            Path.Combine(root, "Projects/Web/work/linked-cache/deps"), Path.Combine(root, "Projects/Web/work/file-linked-cache/deps/package.json"),
            Path.Combine(root, "Projects/Shared/Marketing"), Path.Combine(root, "Projects/Shared/Marketing/package.json"),
            Path.Combine(root, "Projects/Shared/linked-backups/Copy"), Path.Combine(root, "Projects/Shared/file-backups/Copy/package.json") }.Select(Path.GetFullPath).ToArray(),
        ProjectDescriptions = new Dictionary<string, string> {
            ["Projects/Controls/Preferred".Replace('/', Path.DirectorySeparatorChar)] = "Explicitly listed",
            ["Projects/Shared/Marketing".Replace('/', Path.DirectorySeparatorChar)] = "Explicitly listed subproject",
            ["Projects/Web/work/described-cache/deps".Replace('/', Path.DirectorySeparatorChar)] = "Explicitly listed" },
        ProjectPreferences = new Dictionary<string, object> {
            ["Projects/Shared/Marketing".Replace('/', Path.DirectorySeparatorChar)] = new { Favorite = true },
            ["Projects/Web/work/preferred-cache/deps".Replace('/', Path.DirectorySeparatorChar)] = new { Favorite = true } }
    });
    var config = JsonSerializer.Deserialize(configJson, Type("WorkspaceConfig"))!;
    var workspace = Activator.CreateInstance(Type("Workspace"), root, config)!;
    var scan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [workspace, CancellationToken.None])!;
    await scan;
    var result = Property(scan, "Result")!;
    var projects = ((IEnumerable)Property(result, "Projects")!).Cast<object>().ToArray();
    var components = ((IEnumerable)Property(result, "Components")!).Cast<object>().ToArray();
    int passed = 0;
    void Expect(string path, bool component, string? owner = null)
    {
        string folder = Path.GetFullPath(Path.Combine(root, path));
        bool listed = projects.Any(project => (string)Property(project, "Folder")! == folder);
        var match = components.SingleOrDefault(item => (string)Property(item, "Folder")! == folder);
        if (listed == component || (match is not null) != component ||
            owner is not null && (string?)Property(match!, "OwnerFolder") != Path.GetFullPath(Path.Combine(root, owner)))
            throw new Exception($"Unexpected classification: {path} (project={listed}, component={match is not null})");
        Console.WriteLine($"PASS {path}: {(component ? "component" : "project")}");
        passed++;
    }
    Expect("Projects/Controls/Reporting/Hosting", true, "Projects/Controls");
    Expect("Projects/Controls/Other/Assets", true, "Projects/Controls");
    Expect("Projects/Explicit/Deep/Client", true, "Projects/Explicit");
    Expect("Projects/Exec/Deep/Client", true, "Projects/Exec");
    Expect("Projects/ModelAmiral", false);
    Expect("Projects/ModelAmiral/Center/ClientApp", true, "Projects/ModelAmiral");
    Expect("Projects/ModelAmiral/LicenseService/ClientApp", true, "Projects/ModelAmiral");
    Expect("Projects/NodeExe/ClientApp", true, "Projects/NodeExe");
    Expect("Projects/NodeExe/Independent", false);
    foreach (string path in new[] { "Apps/Standalone", "Apps/Source", "Public", "Workspace", "Broken", "IndependentRepo", "Preferred" })
        Expect("Projects/Controls/" + path, false);
    Expect("Projects/NoOwner/Assets", false);
    foreach (string path in new[] { "Projects/Product", "Projects/Latest", "Projects/Contests" }) Expect(path, false);
    foreach (string path in new[] { "Projects/Product/tests/ConsoleRunner", "Projects/Product/__tests__/Client", "Projects/Named", "Projects/Flagged", "Projects/Sdk", "Projects/Framework", "LinkedChecks", "OnlyChecks" })
    {
        string folder = Path.GetFullPath(Path.Combine(root, path));
        if (projects.Any(p => (string)Property(p, "Folder")! == folder) || components.Any(p => (string)Property(p, "Folder")! == folder))
            throw new Exception("Test project should be hidden: " + path);
        passed++;
    }
    if (!File.Exists(Path.Combine(root, "Projects/Product/tests/ConsoleRunner/Runner.csproj"))) throw new Exception("Test sources must remain intact");
    foreach (string path in new[] { "debug-cache/deps", "design-cache/deps", "debug-cache/deps_temp_a1b2c3d4", "cache/deps", "cache/deps/ChildCache/deps" })
    {
        string folder = Path.GetFullPath(Path.Combine(root, "Projects/Web/work/" + path));
        if (projects.Any(project => (string)Property(project, "Folder")! == folder) ||
            components.Any(component => (string)Property(component, "Folder")! == folder))
            throw new Exception("Generated cache should not be a project or component: " + path);
        if (!File.Exists(Path.Combine(folder, "package.json"))) throw new Exception("Cache files must remain intact");
        passed++;
    }
    foreach (string path in new[] { "deps_ssr", "deps_temp_1234abcd" })
    {
        string folder = Path.GetFullPath(Path.Combine(root, "Projects/Web/.vite/" + path));
        if (projects.Any(project => (string)Property(project, "Folder")! == folder)) throw new Exception("Optimizer cache was listed: " + path);
        passed++;
    }
    foreach (string path in new[] { "no-metadata-cache/deps", "unknown/deps_temp_a1b2c3d4", "broken-cache/deps", "unfamiliar-cache/deps",
        "named-cache/deps", "script-cache/deps", "library-cache/deps", "workspace-cache/deps", "source-cache/deps", "entry-cache/deps",
        "mixed-cache/deps", "independent-cache/deps", "worktree-cache/deps", "linked-cache/deps", "file-linked-cache/deps",
        "preferred-cache/deps", "described-cache/deps", "cache/deps/RealChild", "real-app" })
        Expect("Projects/Web/work/" + path, false);
    Expect("Projects/Shared", false);
    Expect("Projects/Shared/Marketing", true, "Projects/Shared");
    Expect("Projects/Shared/Server", true, "Projects/Shared");
    Expect("Projects/Shared/Server/Assets", true, "Projects/Shared");
    Expect("Projects/Shared/Independent", false);
    Expect("Projects/Shared/Worktree", false);
    Expect("Projects/RepositoryOnly", false);
    Expect("Projects/RepositoryOnly/Api", true, "Projects/RepositoryOnly");
    Expect("Projects/RepositoryOnly/Client", true, "Projects/RepositoryOnly");
    Expect("Projects/BackupManager", false);
    if (projects.Where(project => Property(project, "Repository") is not null)
        .GroupBy(project => (string)Property(project, "Repository")!, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() != 1))
        throw new Exception("Each repository must appear exactly once, including linked subprojects");
    passed++;
    foreach (string backup in backupFolders)
    {
        string folder = Path.GetFullPath(Path.Combine(root, backup));
        if (projects.Concat(components).Any(item => string.Equals((string?)Property(item, "Folder"), folder, StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Backup must not be listed as a project or component: " + backup);
        if (!File.Exists(Path.Combine(folder, "package.json"))) throw new Exception("Backup files must remain intact");
        passed++;
    }
    foreach (var component in components.Where(component => (string)Property(component, "OwnerFolder")! == Path.GetFullPath(Path.Combine(root, "Projects/Shared"))))
    {
        if (Property(component, "SharesRepository") is not true || Property(component, "EntryFile") is not string file || !File.Exists(file))
            throw new Exception("Shared-repository components must retain their opening target");
        passed++;
    }
    var subtreeWorkspace = Activator.CreateInstance(Type("Workspace"), Path.Combine(root, "Projects/RepositoryOnly"), config)!;
    var subtreeScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [subtreeWorkspace, CancellationToken.None])!;
    await subtreeScan;
    var subtreeProjects = ((IEnumerable)Property(Property(subtreeScan, "Result")!, "Projects")!).Cast<object>().ToArray();
    if (subtreeProjects.Count(project => string.Equals((string?)Property(project, "Repository"),
        Path.GetFullPath(Path.Combine(root, "Projects/RepositoryOnly")), StringComparison.OrdinalIgnoreCase)) != 1)
        throw new Exception("A repository without a root manifest must still have one root entry");
    passed++;
    var insideWorkspace = Activator.CreateInstance(Type("Workspace"), Path.Combine(root, "Projects/Shared/Server"), config)!;
    var insideScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [insideWorkspace, CancellationToken.None])!;
    await insideScan;
    var insideProjects = ((IEnumerable)Property(Property(insideScan, "Result")!, "Projects")!).Cast<object>().ToArray();
    if (insideProjects.Count(project => string.Equals((string?)Property(project, "Repository"),
        Path.GetFullPath(Path.Combine(root, "Projects/Shared")), StringComparison.OrdinalIgnoreCase)) != 1)
        throw new Exception("Opening a workspace inside a repository must find its ancestor Git root");
    passed++;
    string cacheRoot = Path.Combine(root, "RootCache/deps");
    var rootWorkspace = Activator.CreateInstance(Type("Workspace"), cacheRoot, config)!;
    var rootScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [rootWorkspace, CancellationToken.None])!;
    await rootScan;
    if (!((IEnumerable)Property(Property(rootScan, "Result")!, "Projects")!).Cast<object>()
        .Any(project => (string)Property(project, "Folder")! == cacheRoot)) throw new Exception("Explicit workspace root must remain visible");
    passed++;
    Console.WriteLine($"{passed} scanner checks passed.");

    if (args is ["--verify-repositories", var repositoryWorkspaceRoot, .. var expectedRepositories])
    {
        var realWorkspace = Type("Workspace").GetMethod("Open")!.Invoke(null, [repositoryWorkspaceRoot])!;
        var realScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [realWorkspace, CancellationToken.None])!;
        await realScan;
        var realResult = Property(realScan, "Result")!;
        var actualProjects = ((IEnumerable)Property(realResult, "Projects")!).Cast<object>().ToArray();
        var actualComponents = ((IEnumerable)Property(realResult, "Components")!).Cast<object>().ToArray();
        if (actualProjects.Where(project => Property(project, "Repository") is not null)
            .GroupBy(project => (string)Property(project, "Repository")!, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() != 1))
            throw new Exception("Actual workspace contains duplicate repository entries");
        foreach (var item in actualProjects.Concat(actualComponents))
            if ((bool)Type("BackupFolderDetection").GetMethod("IsBackupFolder", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [Property(item, "Folder")])!) throw new Exception("Actual backup was listed");
        foreach (string repository in expectedRepositories)
        {
            string folder = Path.GetFullPath(repository);
            var entry = actualProjects.Single(project => string.Equals((string?)Property(project, "Repository"), folder, StringComparison.OrdinalIgnoreCase));
            if (!string.Equals((string?)Property(entry, "Folder"), folder, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Actual repository root must own the single row: " + folder);
            Console.WriteLine($"PASS actual repository: {Property(entry, "Name")} | {folder} | changes={Property(Property(entry, "Git")!, "Changes")}");
            foreach (var component in actualComponents.Where(component => string.Equals((string?)Property(component, "OwnerFolder"), folder, StringComparison.OrdinalIgnoreCase)))
                Console.WriteLine("  Component: " + Property(component, "Folder"));
        }
        Console.WriteLine($"PASS actual workspace: {actualProjects.Length} entries; repositories unique; backups excluded.");
    }

    if (args is ["--verify-generated", var workspaceRoot, .. var generatedFolders])
    {
        var actualWorkspace = Type("Workspace").GetMethod("Open")!.Invoke(null, [workspaceRoot])!;
        var actualConfig = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(Property(actualWorkspace, "Config")))!;
        // Verify automatic filtering without changing the user's persisted hidden-folder preferences.
        actualConfig["HiddenFolders"] = null;
        var visibleConfig = JsonSerializer.Deserialize(actualConfig.ToJsonString(), Type("WorkspaceConfig"))!;
        var visibleWorkspace = Activator.CreateInstance(Type("Workspace"), workspaceRoot, visibleConfig)!;
        var actualScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [visibleWorkspace, CancellationToken.None])!;
        await actualScan;
        var actualResult = Property(actualScan, "Result")!;
        var actualProjects = ((IEnumerable)Property(actualResult, "Projects")!).Cast<object>().ToArray();
        foreach (string generated in generatedFolders)
        {
            string folder = Path.GetFullPath(Path.Combine(workspaceRoot, generated));
            if (!File.Exists(Path.Combine(folder, "package.json")) || actualProjects.Any(project =>
                string.Equals((string?)Property(project, "Folder"), folder, StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Actual generated cache verification failed: " + folder);
            Console.WriteLine("PASS actual cache automatically filtered: " + folder);
        }
        Console.WriteLine($"PASS actual workspace with hidden folders enabled in memory: {actualProjects.Length} projects.");
    }

    if (args is ["--hide-tests", var actualRoot])
    {
        var realWorkspace = Type("Workspace").GetMethod("Open")!.Invoke(null, [actualRoot])!;
        var realScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [realWorkspace, CancellationToken.None])!;
        await realScan;
        var realResult = Property(realScan, "Result")!;
        var actualProjects = ((IEnumerable)Property(realResult, "Projects")!).Cast<object>().ToArray();
        bool IsTest(object item) => Property(item, "EntryFile") is string file && (bool)Type("TestProjectDetection").GetMethod("IsTestProject", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [file])!;
        if (actualProjects.Any(IsTest) || actualProjects.Length == 0) throw new Exception("Actual workspace visibility verification failed");
        Console.WriteLine($"PASS actual workspace: {actualProjects.Length} production projects; test projects hidden.");
    }

    if (args.Length == 3 && !args[0].StartsWith("--", StringComparison.Ordinal))
    {
        var realWorkspace = Type("Workspace").GetMethod("Open")!.Invoke(null, [args[0]])!;
        var realScan = (Task)Type("WorkspaceScanner").GetMethod("ScanAsync")!.Invoke(null, [realWorkspace, CancellationToken.None])!;
        await realScan;
        var realResult = Property(realScan, "Result")!;
        var realProjects = ((IEnumerable)Property(realResult, "Projects")!).Cast<object>();
        var realComponents = ((IEnumerable)Property(realResult, "Components")!).Cast<object>();
        string expectedFolder = Path.GetFullPath(args[1]);
        string expectedOwner = Path.GetFullPath(args[2]);
        if (realProjects.Any(item => string.Equals((string?)Property(item, "Folder"), expectedFolder, StringComparison.OrdinalIgnoreCase)) ||
            !realComponents.Any(item => string.Equals((string?)Property(item, "Folder"), expectedFolder, StringComparison.OrdinalIgnoreCase) &&
                string.Equals((string?)Property(item, "OwnerFolder"), expectedOwner, StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Real workspace component classification failed: " + expectedFolder);
        Console.WriteLine($"PASS real workspace: {expectedFolder} belongs to {expectedOwner}");
    }
}
finally
{
    Directory.Delete(root, recursive: true);
}
