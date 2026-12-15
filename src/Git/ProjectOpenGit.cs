using System.IO;

namespace DevWorkspace;

internal static class ProjectOpenGit
{
    internal static async Task<GitWorkbenchState?> CheckAsync(string repository, CancellationToken token)
    {
        var git = new GitWorkbench(repository);
        var before = await git.ReadAsync(token);
        if (before.Remotes.Length == 0)
            return null;

        if (before.Upstream is { } target && before.Remotes.Contains(target.Remote, StringComparer.Ordinal))
            await git.FetchBranchAsync(target, token);
        else
            foreach (string remote in before.Remotes)
                await git.FetchAsync(remote, token);

        var current = await git.ReadAsync(token);
        if (current.Status.HeadRef != before.Status.HeadRef || current.Status.CommitId != before.Status.CommitId ||
            current.Upstream != before.Upstream)
            throw new IOException(Loc.Text("L4788F7C20E75"));
        return current;
    }

    internal static bool NeedsChoice(GitWorkbenchState state) =>
        state.Upstream is null || !state.Remotes.Contains(state.Upstream.Remote, StringComparer.Ordinal) ||
        !state.Status.Behind.HasValue || state.Status.Behind > 0;

    internal static string? PullBlockReason(GitWorkbenchState state) =>
        state.PullBlockReason ?? (!state.Status.Behind.HasValue ? Loc.Text("OpenGitNoTracking") :
            state.Status.Ahead > 0 && state.Status.Behind > 0 ? Loc.Text("OpenGitDiverged") : null);

    internal static async Task PullAsync(string repository, GitWorkbenchState expected, CancellationToken token)
    {
        if (PullBlockReason(expected) is { } reason)
            throw new IOException(reason);
        var git = new GitWorkbench(repository);
        await git.PullAsync(expected, token);
        if ((await git.ReadAsync(token)).Status.Behind is not 0)
            throw new IOException(Loc.Text("L4788F7C20E75"));
    }
}
