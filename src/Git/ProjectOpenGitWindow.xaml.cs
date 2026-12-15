using System.ComponentModel;
using System.IO;
using System.Windows;
using DevExpress.Xpf.Core;

namespace DevWorkspace;

public partial class ProjectOpenGitWindow : ThemedWindow
{
    private readonly string _repository;
    private readonly CancellationTokenSource _closing;
    private GitWorkbenchState? _state;

    internal ProjectOpenGitWindow(ProjectEntry project, CancellationToken token)
    {
        InitializeComponent();
        _repository = project.Repository!;
        _closing = CancellationTokenSource.CreateLinkedTokenSource(token);
        ProjectInfo.Text = project.Name;
        Closed += (_, _) => _closing.Cancel();
        Loaded += async (_, _) => await CheckAsync();
    }

    private async Task CheckAsync()
    {
        try
        {
            _state = await Task.Run(() => ProjectOpenGit.CheckAsync(_repository, _closing.Token));
            if (_closing.IsCancellationRequested) return;
            if (_state is null || !ProjectOpenGit.NeedsChoice(_state))
            {
                DialogResult = true;
                return;
            }
            Progress.Visibility = Visibility.Collapsed;
            bool behind = _state.Status.Behind > 0;
            Heading.Text = Loc.Text(behind ? "OpenGitIncomingTitle" : "OpenGitUnverifiedTitle");
            Summary.Text = behind
                ? Loc.Format("OpenGitIncoming", _state.Status.Behind, _state.Status.Branch, _state.Status.Upstream)
                : Loc.Text("OpenGitNoTracking");
            string? reason = ProjectOpenGit.PullBlockReason(_state);
            Detail.Text = reason ?? Loc.Text("OpenGitChoiceHint");
            ContinueButton.Visibility = PullButton.Visibility = Visibility.Visible;
            PullButton.IsEnabled = behind && reason is null;
            PullButton.ToolTip = reason;
            if (!PullButton.IsEnabled) ContinueButton.Focus();
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            ShowError(ex, pulling: false);
        }
    }

    private async void PullClick(object sender, RoutedEventArgs e)
    {
        if (_state is null || !PullButton.IsEnabled) return;
        PullButton.IsEnabled = ContinueButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Heading.Text = Loc.Text("OpenGitPulling");
        try
        {
            await Task.Run(() => ProjectOpenGit.PullAsync(_repository, _state, _closing.Token));
            if (!_closing.IsCancellationRequested) DialogResult = true;
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            ShowError(ex, pulling: true);
        }
    }

    private void ShowError(Exception error, bool pulling)
    {
        if (_closing.IsCancellationRequested) return;
        Progress.Visibility = Visibility.Collapsed;
        Heading.Text = Loc.Text(pulling ? "OpenGitPullFailed" : "OpenGitUnverifiedTitle");
        Summary.Text = Loc.Text(pulling ? "OpenGitPullFailedHint" : "OpenGitFetchFailedHint");
        Detail.Text = Loc.Text("OpenGitContinueHint");
        ErrorDetail.Text = error.Message;
        PullButton.Visibility = Visibility.Collapsed;
        ContinueButton.Visibility = Visibility.Visible;
        ContinueButton.IsEnabled = true;
        ContinueButton.Focus();
    }

    private void ContinueClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
