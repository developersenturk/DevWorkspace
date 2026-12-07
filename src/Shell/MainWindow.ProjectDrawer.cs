using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace DevWorkspace;

public partial class MainWindow
{
    private IReadOnlyList<ProjectComponent> _projectComponents = [];

    private ProjectEntry? _drawerProject;
    private ProjectEntry? _firstProjectClick;
    private readonly Dictionary<string, NuGetScanState> _nuGetStates = new(StringComparer.OrdinalIgnoreCase);

    private async void ProjectRowLeftClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0 ||
            e.OriginalSource is not DependencyObject source)
        {
            _firstProjectClick = null;
            return;
        }

        var hit = ProjectTableView.CalcHitInfo(source);
        var project = hit.InRowCell ? ProjectGrid.GetRow(hit.RowHandle) as ProjectEntry : null;
        if (e.ClickCount > 1 && (project is not null || ProjectGrid.IsGroupRowHandle(hit.RowHandle)))
        {
            bool open = e.ClickCount == 2 && project is not null && ReferenceEquals(_firstProjectClick, project);
            _firstProjectClick = null;
            e.Handled = true;
            if (open && project is not null)
            {
                try
                {
                    bool showDiff = await ShouldOpenDiffOnDoubleClickAsync(project, _session.OpenDiffOnDoubleClick, _closing.Token);
                    if (_closing.IsCancellationRequested || !ReferenceEquals(ProjectGrid.SelectedItem, project)) return;
                    if (showDiff)
                        OpenProjectDiff(project);
                    else
                        OpenProject(project);
                }
                catch (OperationCanceledException) when (_closing.IsCancellationRequested) { }
            }
            return;
        }

        _firstProjectClick = e.ClickCount == 1 ? project : null;
        if (project is not null)
            ShowProjectDrawer(project);
    }

    internal static async Task<bool> ShouldOpenDiffOnDoubleClickAsync(ProjectEntry project, bool enabled, CancellationToken token)
    {
        if (!enabled || project.Repository is null) return false;
        // The grid snapshot may be stale: decide before opening any Git pane.
        var status = await GitStatus.ReadAsync(project.Repository, token);
        return status.State == GitState.Changed && status.Files is { Count: > 0 };
    }

    private void ShowProjectDrawer(ProjectEntry project, bool activate = true)
    {
        _drawerProject = project;
        RefreshResumeNote(project);
        ProjectDrawer.DataContext = project;
        DrawerEntryName.Text = Path.GetFileName(project.EntryFile) ?? "";
        DrawerEntryName.Visibility = project.EntryFile is null ? Visibility.Collapsed : Visibility.Visible;
        DrawerOpenButton.Visibility = Visibility.Visible;
        DrawerOpenButton.IsEnabled = Directory.Exists(project.Folder);
        DrawerOpenButton.Content = project.Kind switch
        {
            "Visual Studio" => Loc.Text("L686C9A600047"),
            _ => Loc.Text("L439CC142CAA2")
        };
        string description = _workspace?.DescriptionFor(project.RelativePath) ?? "";
        DrawerPurposeText.Text = description;
        DrawerPurposeText.Visibility = string.IsNullOrWhiteSpace(description) ? Visibility.Collapsed : Visibility.Visible;
        DrawerGitDetail.Visibility = string.IsNullOrWhiteSpace(project.Git.Detail) ? Visibility.Collapsed : Visibility.Visible;
        bool folderExists = Directory.Exists(project.Folder);
        DrawerBranch.Visibility = string.IsNullOrWhiteSpace(project.Git.Branch) ? Visibility.Collapsed : Visibility.Visible;
        DrawerOpenFolderButton.IsEnabled = folderExists;
        DrawerOpenFolderButton.Style = (Style)ProjectDrawer.FindResource("DrawerAction");
        DrawerGitButton.Visibility = project.Repository is null ? Visibility.Collapsed : Visibility.Visible;
        bool active = !project.Preference.Archived;
        DrawerGitInitButton.Visibility = active && project.Repository is null && folderExists
            ? Visibility.Visible : Visibility.Collapsed;
        bool hasActions = project.Repository is not null && folderExists;
        bool hasCompose = active && ProjectIntegrations.HasCompose(project);
        var nuGet = active ? GetNuGetState(project) : null;
        DrawerNuGetCard.DataContext = nuGet;
        DrawerNuGetCard.Visibility = nuGet is null ? Visibility.Collapsed : Visibility.Visible;
        DrawerActionsButton.Visibility = hasActions ? Visibility.Visible : Visibility.Collapsed;
        DrawerComposeButton.Visibility = hasCompose ? Visibility.Visible : Visibility.Collapsed;
        DrawerCommandsButton.Visibility = folderExists ? Visibility.Visible : Visibility.Collapsed;
        DrawerToolsCard.Visibility = active && folderExists ? Visibility.Visible : Visibility.Collapsed;
        var components = _projectComponents
            .Where(component => component.OwnerFolder.Equals(project.Folder, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(component => component.Folder, StringComparer.OrdinalIgnoreCase)
            .OrderBy(component => component.Folder, StringComparer.OrdinalIgnoreCase)
            .Select(component => new
            {
                Component = component,
                Detail = $"{component.Role} · {component.Kind} · {Path.GetRelativePath(project.Folder, component.Folder)}",
                Action = component.SharesRepository ? Loc.Text("L439CC142CAA2") :
                    IsComponentLinked(component) ? Loc.Text("L150C17378129") : Loc.Text("L1E9D51D99DCE")
            }).ToArray();
        DrawerComponents.ItemsSource = components;
        DrawerComponentsCard.Visibility = components.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (ProjectPane.IsClosed)
            WorkbenchDock.DockController.Restore(ProjectPane);
        if (activate)
            WorkbenchDock.DockController.Activate(ProjectPane, false);
    }

    private bool IsComponentLinked(ProjectComponent component) =>
        _workspace?.Config.LinkedProjects?.Contains(component.Folder, StringComparer.OrdinalIgnoreCase) == true;

    private async void DrawerToggleComponentClick(object sender, RoutedEventArgs e)
    {
        if (_busy || _workspace is not { } workspace || _drawerProject is not { } owner ||
            sender is not Button { Tag: ProjectComponent component })
            return;

        if (component.SharesRepository)
        {
            if (VisualStudioInstallations.Supports(component.EntryFile))
                await OpenVisualStudioAsync(component.EntryFile!);
            else
                OpenProjectInEditor(component.Folder);
            return;
        }

        await SetComponentRowAsync(workspace, component.Folder, owner.RelativePath, IsComponentLinked(component), returnToOwner: false);
    }

    private Task SetComponentRowAsync(Workspace workspace, string folder, string ownerPath, bool hide, bool returnToOwner) =>
        SetComponentRowsAsync(workspace, [folder], ownerPath, hide, returnToOwner);

    private async Task SetComponentRowsAsync(Workspace workspace, string[] folders, string ownerPath, bool hide, bool returnToOwner)
    {
        if (_busy)
            return;
        try
        {
            _workspace = hide ? workspace.RemoveLinks(folders) : workspace.AddLinks(folders);
            await RefreshAsync();
            if (_workspace?.Root == workspace.Root)
            {
                if (FindComponentOwner(ownerPath) is { } owner)
                {
                    if (returnToOwner)
                        NavigateToComponentOwner(owner);
                    else
                        ShowProjectDrawer(owner, activate: false);
                }
                StatusText.Text = hide ? Loc.Format("LBB2D3A065922", folders.Length) : Loc.Format("L6F970DD00F4F", folders.Length);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            StatusText.Text = ex.Message;
        }
    }

    private ProjectEntry? FindComponentOwner(string relativePath) =>
        _projects.Concat(_archivedProjects).FirstOrDefault(project =>
            project.RelativePath.Equals(relativePath, StringComparison.OrdinalIgnoreCase));

    private void NavigateToComponentOwner(ProjectEntry owner)
    {
        SearchBox.Text = "";
        BuildNavigation(owner.Preference.Archived ? ArchivedProjectsKey : "all");
        ProjectGrid.UnselectAll();
        FocusProject(owner);
        ShowProjectDrawer(owner);
    }

    private void RefreshProjectDrawer()
    {
        if (_drawerProject is not { } previous)
            return;

        var current = _visibleProjects.FirstOrDefault(project =>
            project.RelativePath.Equals(previous.RelativePath, StringComparison.OrdinalIgnoreCase) &&
            project.Folder.Equals(previous.Folder, StringComparison.OrdinalIgnoreCase));
        if (current is null)
            CloseProjectDrawer();
        else
            ShowProjectDrawer(current, activate: false);
    }

    private void CloseProjectDrawer()
    {
        if (!ProjectPane.IsClosed)
            WorkbenchDock.DockController.Close(ProjectPane);
    }

    private void OpenDrawerAfterKeyboardNavigation(Key key)
    {
        if (key is not (Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown) ||
            (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!_busy && ProjectGrid.IsKeyboardFocusWithin &&
                ProjectGrid.GetRow(ProjectTableView.FocusedRowHandle) is ProjectEntry project)
                ShowProjectDrawer(project);
        });
    }

    private void DrawerOpenProjectClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project)
            OpenProject(project);
    }

    private void DrawerOpenFolderClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project && OpenPath(project.Folder))
            RememberOpened(project);
    }

    private void DrawerCopyPathClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project)
            CopyProjectPath(project);
    }

    private void DrawerGitClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { Repository: not null } project)
            OpenGitWorkbench(project);
    }

    private void DrawerGitInitClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { Repository: null } project)
            InitializeProjectGitAsync(project);
    }

    private void DrawerPurposeClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project)
            OpenProjectDetail(ProjectDetailView.Purpose, project);
    }

    private void DrawerDocumentsClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project)
            OpenProjectDetail(ProjectDetailView.Documents, project);
    }

    private void DrawerToolClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project && sender is Button { Tag: string tag } &&
            Enum.TryParse<ProjectToolView>(tag, out var view))
            ShowProjectTools(view, project);
    }

    private async void DrawerNuGetScanClick(object sender, RoutedEventArgs e)
    {
        if (_drawerProject is { } project && GetNuGetState(project) is { CanScan: true } state && await EnsureSdkAsync())
            await state.ScanAsync(project, _closing.Token);
    }

    private NuGetScanState? GetNuGetState(ProjectEntry project)
    {
        if (!ProjectIntegrations.HasNuGet(project))
            return null;
        string path = project.EntryFile!;
        if (!_nuGetStates.TryGetValue(path, out var state))
        {
            state = new(_session.NuGetScans.GetValueOrDefault(path), result =>
            {
                _session.NuGetScans[path] = result;
                RememberWorkspaceActivity();
                _session.Save();
            }, _closing.Token);
            state.PropertyChanged += (_, _) =>
            {
                if (state.CanScan)
                    UpdateDashboard();
            };
            _nuGetStates.Add(path, state);
        }
        return state;
    }
}
