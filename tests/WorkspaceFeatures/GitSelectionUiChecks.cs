using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DevExpress.Xpf.Editors;
using DevWorkspace;

internal static class GitSelectionUiChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    internal static Window Preview(string language)
    {
        Loc.Initialize(language);
        Application.Current.Resources.MergedDictionaries.Add(Loc.CreateResources());
        var owner = new MainWindow();
        typeof(MainWindow).GetMethod("StopWatchingProjectColumnWidths", Private)!.Invoke(owner, null);
        var project = new ProjectEntry("Git selection sample", "", "sample", Environment.CurrentDirectory, null, "", Environment.CurrentDirectory, new(GitState.Changed));
        var view = new GitWorkbenchView(owner, project);
        var files = new GitFileChange[] { new("first.txt", '.', 'M'), new("second.txt", '.', 'M'), new("third.txt", '?', '?') };
        var status = new GitStatus(GitState.Changed, "main", 3, Files: files, HeadRef: "refs/heads/main", CommitId: "abc123", Remotes: ["origin", "backup"]);
        var state = new GitWorkbenchState(status, "", null, new("origin", "refs/heads/main", false), ["origin", "backup"]);
        var branches = new[] { new GitReference("refs/heads/main", true, "refs/remotes/origin/main", "abc123"), new GitReference("refs/heads/feature", false, CommitId: "def456") };
        var picker = (ComboBoxEdit)view.FindName("BranchPicker");
        picker.ItemsSource = branches; picker.SelectedItem = branches[0];
        typeof(GitWorkbenchView).GetMethod("LoadState", Private)!.Invoke(view, [state, new GitRemote[] { new("origin", "https://example.invalid/origin"), new("backup", "https://example.invalid/backup") }]);
        typeof(GitWorkbenchView).GetMethod("UpdateActions", Private)!.Invoke(view, null);
        var window = new Window { Title = "Git selection preview", Content = view, Width = 410, Height = 730 };
        window.Closed += (_, _) => { view.Release(); owner.Close(); };
        return window;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        foreach (var language in new[] { "tr", "en" })
        foreach (var theme in new[] { DevExpress.Xpf.Core.LightweightTheme.Win11Light, DevExpress.Xpf.Core.LightweightTheme.Win11Dark })
        {
            App.ApplyTheme(theme);
            var window = Preview(language);
            var view = (GitWorkbenchView)window.Content;
            window.Show(); window.UpdateLayout();
            void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Pump();
            var list = (ListBoxEdit)view.FindName("WorkingFiles");
            var files = (GitFileChange[])list.ItemsSource;
            list.SelectAll(); Pump();
            check(list.SelectedItems.Count == 3, "Multiple files selected");
            FrameworkElement Row(GitFileChange file) => Descendants(list).OfType<Grid>().First(row => ReferenceEquals(row.DataContext, file) && row.ToolTip is not null);
            void ClickRight(FrameworkElement row)
            {
                row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = Mouse.PreviewMouseDownEvent });
                row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = Mouse.PreviewMouseUpEvent });
                Pump();
            }
            ContextMenu Menu() => (ContextMenu)typeof(GitWorkbenchView).GetField("_fileMenu", Private)!.GetValue(view)!;
            ClickRight(Row(files[1]));
            check(Menu().IsOpen, "Menu opens on first right-click");
            check(list.SelectedItems.Count == 3, "Right-click preserves all selected files");
            check(((MenuItem)Menu().Items[0]).Header.ToString()!.Contains('3'), "Menu action includes the entire selection");
            Menu().IsOpen = false;
            list.UnSelectAll(); list.SelectedItem = files[0]; Pump();
            ClickRight(Row(files[2]));
            check(Menu().IsOpen && list.SelectedItems.Count == 1 && ReferenceEquals(list.SelectedItem, files[2]), "Right-click on an unselected row selects only that file");
            Menu().IsOpen = false;
            list.SelectAll(); Pump();
            list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list), Environment.TickCount, Key.Apps) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Pump();
            check(Menu().IsOpen && list.SelectedItems.Count == 3, "Keyboard context menu preserves multiple selection");
            Menu().IsOpen = false;
            var branch = (ComboBoxEdit)view.FindName("BranchPicker");
            var remote = (ComboBoxEdit)view.FindName("FetchRemote");
            remote.SelectedItem = ((GitRemote[])remote.ItemsSource)[1];
            branch.SelectedItem = ((GitReference[])branch.ItemsSource)[1]; Pump();
            check(((TextBlock)view.FindName("BranchStatus")).Text.Contains("feature → backup/feature"), "Selected target is visible");
            check(((Button)view.FindName("PushButton")).IsEnabled, "Inactive selected branch can be pushed");
            check(!((Button)view.FindName("PullButton")).IsEnabled, "Pull cannot change a different checked-out branch");
            check(!((MenuItem)view.FindName("CommitPushMenuItem")).IsEnabled, "Commit and push cannot target a different local branch");
            check(branch.TranslatePoint(new Point(), view).Y == remote.TranslatePoint(new Point(), view).Y, "Branch and Remote are side by side");
            window.Close(); Pump();
        }
    }
}
