using System.IO;
using DevWorkspace;

internal static class ProjectOpenGitChecks
{
    internal static async Task<string> Git(string folder, params string[] args)
    {
        var (code, output, error) = await GitProjectOperations.RunAsync(folder, args, default);
        if (code != 0) throw new Exception(error);
        return output.Trim();
    }

    internal static async Task<(string Work, string Peer)> PrepareAsync(string root)
    {
        string work = Path.Combine(root, "Çalışma kopyası");
        string remote = Path.Combine(root, "remote.git");
        string peer = Path.Combine(root, "peer");
        Directory.CreateDirectory(work);
        await Git(work, "init", "-b", "main");
        await ConfigureAsync(work);
        await File.WriteAllTextAsync(Path.Combine(work, "file.txt"), "initial\n");
        await Git(work, "add", ".");
        await Git(work, "commit", "-m", "initial");
        await Git(work, "init", "--bare", remote);
        await Git(work, "remote", "add", "origin", remote);
        await Git(work, "push", "-u", "origin", "main:team");
        await Git(work, "clone", "--branch", "team", remote, peer);
        await ConfigureAsync(peer);
        await AdvanceAsync(peer, "incoming");
        return (work, peer);
    }

    private static async Task ConfigureAsync(string folder)
    {
        await Git(folder, "config", "user.name", "Opening Checks");
        await Git(folder, "config", "user.email", "opening@example.invalid");
        await Git(folder, "config", "commit.gpgSign", "false");
        await Git(folder, "config", "core.autocrlf", "false");
    }

    private static async Task AdvanceAsync(string folder, string message)
    {
        await File.WriteAllTextAsync(Path.Combine(folder, "file.txt"), message + "\n");
        await Git(folder, "commit", "-am", message);
        await Git(folder, "push");
    }

    internal static async Task RunAsync(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "DevWorkspace-open-git-" + Guid.NewGuid().ToString("N"));
        async Task Reject(Func<Task> action, string message)
        {
            try { await action(); }
            catch (IOException) { check(true, message); return; }
            throw new Exception(message);
        }
        try
        {
            var (work, peer) = await PrepareAsync(root);
            string original = await Git(work, "rev-parse", "HEAD");
            check((await GitStatus.ReadAsync(work, default)).Behind == 0, "A remote push is invisible to the stale local status");
            var incoming = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(incoming.Status.Behind == 1 && ProjectOpenGit.NeedsChoice(incoming), "Opening fetch discovers incoming commits");
            check(incoming.Upstream == new GitDestination("origin", "refs/heads/team", false), "Check honors a differently named upstream branch");
            check(ProjectOpenGit.PullBlockReason(incoming) is null, "Clean incoming changes allow pull");
            check(await Git(work, "rev-parse", "HEAD") == original && File.ReadAllText(Path.Combine(work, "file.txt")) == "initial\n",
                "Fetch and choosing current files preserve HEAD and working files");
            check((await GitStatus.ReadAsync(work, default)).State == GitState.Clean, "Fetch preserves the index");

            await File.WriteAllTextAsync(Path.Combine(work, "file.txt"), "local edit\n");
            var dirty = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(dirty.Status.Behind == 1 && ProjectOpenGit.PullBlockReason(dirty) is not null, "Dirty worktree still warns but blocks pull");
            await Reject(() => ProjectOpenGit.PullAsync(work, dirty, default), "Pull cannot overwrite local edits");
            await Reject(() => ProjectOpenGit.PullAsync(work, incoming, default), "Edits made after the prompt also block pull");
            check(File.ReadAllText(Path.Combine(work, "file.txt")) == "local edit\n", "Failed pull preserves edits");
            await Git(work, "add", "file.txt");
            var staged = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(ProjectOpenGit.PullBlockReason(staged) is not null, "Staged changes block pull");
            await Git(work, "restore", "--staged", "file.txt");
            await Git(work, "restore", "file.txt");
            string marker = Path.Combine(work, ".git", "MERGE_HEAD");
            await File.WriteAllTextAsync(marker, original);
            var merging = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(ProjectOpenGit.PullBlockReason(merging) is not null, "Ongoing Git operations block pull");
            File.Delete(marker);

            await ProjectOpenGit.PullAsync(work, incoming, default);
            check(await Git(work, "rev-parse", "HEAD") == await Git(peer, "rev-parse", "HEAD"), "Pull fast-forwards to the incoming commit");
            check(File.ReadAllText(Path.Combine(work, "file.txt")) == "incoming\n", "Pull updates working files");
            var current = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(current.Status.Behind == 0 && !ProjectOpenGit.NeedsChoice(current), "Current projects open without a choice prompt");
            check(ProjectOpenGit.NeedsChoice(current with { Upstream = new("missing", "refs/heads/team", false) }),
                "An unavailable upstream remote is never reported as verified");
            check(await Git(work, "config", "branch.main.merge") == "refs/heads/team", "Pull preserves upstream configuration");
            await Reject(() => ProjectOpenGit.PullAsync(work, incoming, default), "A stale prompt cannot pull after HEAD changes");

            await File.WriteAllTextAsync(Path.Combine(work, "local.txt"), "local commit\n");
            await Git(work, "add", "local.txt");
            await Git(work, "commit", "-m", "local");
            await AdvanceAsync(peer, "second incoming");
            var diverged = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(diverged.Status.Ahead == 1 && diverged.Status.Behind == 1, "Fetch detects both local and incoming commits");
            check(ProjectOpenGit.PullBlockReason(diverged) == Loc.Text("OpenGitDiverged"), "Divergence is explained before offering pull");
            await Reject(() => ProjectOpenGit.PullAsync(work, diverged, default), "Diverged histories are never merged automatically");

            await Git(work, "switch", "-c", "untracked");
            var untracked = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(ProjectOpenGit.NeedsChoice(untracked) && ProjectOpenGit.PullBlockReason(untracked) is not null,
                "No upstream is reported as unverified rather than current");
            await Git(work, "switch", "--detach");
            var detached = (await ProjectOpenGit.CheckAsync(work, default))!;
            check(ProjectOpenGit.NeedsChoice(detached) && ProjectOpenGit.PullBlockReason(detached) is not null, "Detached HEAD cannot pull");
            await Git(work, "switch", "main");
            string beforeFailure = await Git(work, "rev-parse", "HEAD");
            await Git(work, "remote", "set-url", "origin", Path.Combine(root, "missing.git"));
            await Reject(async () => { await ProjectOpenGit.CheckAsync(work, default); }, "Fetch failure is surfaced for an explicit continue decision");
            check(await Git(work, "rev-parse", "HEAD") == beforeFailure, "Failed fetch leaves the branch untouched");
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            try { await ProjectOpenGit.CheckAsync(work, cancelled.Token); throw new Exception("Cancellation ignored"); }
            catch (OperationCanceledException) { check(true, "Cancellation stops the opening check"); }
            await Git(work, "remote", "remove", "origin");
            check(await ProjectOpenGit.CheckAsync(work, default) is null, "Repositories without remotes open normally");
        }
        finally { Cleanup(root); }
    }

    internal static void Cleanup(string root)
    {
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(root, recursive: true);
    }
}
