using System.IO;
using DevWorkspace;

internal static class GitTargetChecks
{
    internal static async Task RunAsync(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "DevWorkspace-targets-" + Guid.NewGuid().ToString("N"));
        string work = Path.Combine(root, "work");
        string origin = Path.Combine(root, "origin.git");
        string other = Path.Combine(root, "other.git");
        Directory.CreateDirectory(work);
        async Task<string> Git(string folder, params string[] args)
        {
            var (code, output, error) = await GitProjectOperations.RunAsync(folder, args, default);
            if (code != 0) throw new Exception(error);
            return output.Trim();
        }
        async Task Reject(Func<Task> action, string message)
        {
            try { await action(); }
            catch (IOException) { check(true, message); return; }
            throw new Exception(message);
        }
        try
        {
            await Git(work, "init", "-b", "main");
            await Git(work, "config", "user.name", "Target Tests");
            await Git(work, "config", "user.email", "targets@example.invalid");
            await Git(work, "config", "commit.gpgSign", "false");
            await File.WriteAllTextAsync(Path.Combine(work, "file.txt"), "initial\n");
            await Git(work, "add", "."); await Git(work, "commit", "-m", "initial");
            string initial = await Git(work, "rev-parse", "HEAD");
            await Git(work, "init", "--bare", origin); await Git(work, "init", "--bare", other);
            await Git(work, "remote", "add", "origin", origin); await Git(work, "remote", "add", "other", other);
            await Git(work, "push", "-u", "origin", "main:release");
            await Git(work, "branch", "feature/local");
            await Git(work, "switch", "feature/local");
            await File.WriteAllTextAsync(Path.Combine(work, "file.txt"), "feature\n");
            await Git(work, "commit", "-am", "feature");
            string featureCommit = await Git(work, "rev-parse", "HEAD");
            await Git(work, "switch", "main");
            var git = new GitWorkbench(work);
            var state = await git.ReadAsync(default);
            var refs = await git.ReadReferencesAsync(default);
            var main = refs.Single(branch => branch.FullName == "refs/heads/main");
            var feature = refs.Single(branch => branch.FullName == "refs/heads/feature/local");
            check(GitWorkbench.DestinationFor(state, main, "origin")?.Ref == "refs/heads/release", "Renamed upstream is honored on its remote");
            var target = GitWorkbench.DestinationFor(state, feature, "other")!;
            check(target == new GitDestination("other", "refs/heads/feature/local", false), "Selected branch and remote define push destination");
            check(GitWorkbench.DestinationFor(state, main, null) is null, "No implicit remote when none is selected");
            await git.PushBranchAsync(state, feature, target, default);
            check(await Git(other, "rev-parse", "refs/heads/feature/local") == featureCommit, "Inactive selected branch is pushed to selected remote");
            check(await Git(origin, "rev-parse", "refs/heads/release") == initial, "Other remote remains untouched");
            check(await Git(work, "symbolic-ref", "HEAD") == "refs/heads/main", "Push does not switch the checked-out branch");
            check(await Git(work, "rev-parse", "HEAD") == initial, "Push preserves worktree HEAD");
            await Git(work, "update-ref", "refs/remotes/other/feature/local", initial);
            await Git(work, "update-ref", "refs/remotes/origin/feature/local", initial);
            await git.FetchBranchAsync(target, default);
            check(await Git(work, "rev-parse", "refs/remotes/other/feature/local") == featureCommit, "Fetch updates selected remote branch");
            check(await Git(work, "rev-parse", "refs/remotes/origin/feature/local") == initial, "Fetch leaves other remote tracking refs untouched");
            await Git(work, "update-ref", feature.FullName, initial);
            await Reject(() => git.PushBranchAsync(state, feature, target, default), "Changed source branch is rejected before push");
            await Git(work, "update-ref", feature.FullName, featureCommit);
            await Git(work, "push", "other", "feature/local:main");
            var mainOther = GitWorkbench.DestinationFor(state, main, "other")!;
            await git.PullFromAsync(state, mainOther, default);
            check(await Git(work, "rev-parse", "HEAD") == featureCommit, "Pull uses selected remote instead of configured upstream");
            check(await Git(work, "config", "branch.main.remote") == "origin", "Explicit pull preserves configured upstream");
            var clean = await git.ReadAsync(default);
            await File.WriteAllTextAsync(Path.Combine(work, "file.txt"), "dirty\n");
            await Reject(() => git.PullFromAsync(clean, mainOther, default), "Dirty worktree blocks pull");
            await Git(work, "restore", "file.txt");
            await Reject(() => git.FetchBranchAsync(new("missing", "refs/heads/main", false), default), "Missing remote is rejected");
            await Reject(() => git.FetchBranchAsync(new("other", "refs/heads/../invalid", false), default), "Invalid branch ref is rejected");
            await Reject(() => git.PullFromAsync(state, mainOther, default), "Changed HEAD blocks stale pull");
        }
        finally
        {
            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(root, true);
        }
    }
}
