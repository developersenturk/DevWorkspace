using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DevExpress.Xpf.Core;
using DevExpress.Xpf.Grid;
using DevWorkspace;

internal static class ProjectWorkflowChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "DevWorkspace-opening-" + Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "Türkçe proje & workspace");
        Directory.CreateDirectory(folder);
        try
        {
            ProjectEntry Project(string kind, string? file) => new("Example", "Projects", "Example", folder,
                file is null ? null : Path.Combine(folder, file), kind, null, new(GitState.None));
            foreach (var (kind, file) in new[] { ("Flutter / Dart", "pubspec.yaml"), ("React", "package.json"),
                ("Python", "pyproject.toml"), ("Rust", "Cargo.toml"), ("Git", (string?)null) })
                check(ProjectOpening.TargetPath(Project(kind, file)) == folder, kind + " opens its entire project folder");
            foreach (string file in new[] { "Example.sln", "Example.slnx", "Example.csproj", "Example.vbproj", "Example.fsproj", "Example.vcxproj" })
            {
                var project = Project("Visual Studio", file);
                check(ProjectOpening.TargetPath(project) == project.EntryFile, file + " retains its Visual Studio target");
            }
            var info = ProjectOpening.EditorStartInfo(@"C:\Editor Path\Code.exe", folder);
            check(info.ArgumentList.SequenceEqual(new[] { "--new-window", folder }), "Editor receives one complete literal folder argument, including spaces and Unicode");
            check(info.WorkingDirectory == folder && info.UseShellExecute, "Editor starts from the project root without shell command construction");

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var main = new MainWindow();
            try
            {
                typeof(MainWindow).GetMethod("StopWatchingProjectColumnWidths", flags)!.Invoke(main, null);
                var grid = (GridControl)main.FindName("ProjectGrid");
                var template = grid.Columns.Single(column => column.FieldName == "Git.PushLabel").CellTemplate;
                var basis = new GitStatus(GitState.Clean, "main", 0, 0, 0,
                    HeadRef: "refs/heads/main", CommitId: "01234567", Upstream: "origin/main");
                (GitStatus Git, GitPushState State, string Palette)[] samples =
                [
                    (new(GitState.None), GitPushState.None, "Muted"),
                    (new(GitState.Changed, "main", 5), GitPushState.NoCommits, "Muted"),
                    (basis with { HeadRef = null }, GitPushState.Detached, "Warning"),
                    (basis with { Upstream = null }, GitPushState.NotConfigured, "Warning"),
                    (basis with { Ahead = null }, GitPushState.NotConfigured, "Warning"),
                    (basis with { Ahead = 3, Behind = 2 }, GitPushState.PendingPush, "Pending"),
                    (basis with { Behind = 4 }, GitPushState.PendingPull, "Info"),
                    (basis, GitPushState.Current, "Success"),
                    (basis with { State = GitState.Changed, Changes = 280 }, GitPushState.Current, "Success")
                ];
                foreach (string language in new[] { "tr", "en" })
                foreach (var theme in new[] { LightweightTheme.Win11Light, LightweightTheme.Win11Dark })
                {
                    Loc.Initialize(language);
                    App.ApplyTheme(theme);
                    var stack = new StackPanel();
                    var presenters = samples.Select(sample =>
                    {
                        var presenter = new ContentPresenter {
                            Content = new { RowData = new { Row = Project("Git", null) with { Git = sample.Git } } },
                            ContentTemplate = template };
                        stack.Children.Add(presenter);
                        return presenter;
                    }).ToArray();
                    var host = new Window { Content = stack, Width = 350, SizeToContent = SizeToContent.Height, ShowInTaskbar = false };
                    try
                    {
                        host.Show();
                        host.UpdateLayout();
                        Pump();
                        for (int index = 0; index < samples.Length; index++)
                        {
                            var sample = samples[index];
                            var badge = (Border)VisualTreeHelper.GetChild(presenters[index], 0);
                            var label = (TextBlock)badge.Child;
                            string context = $"{theme.Name}/{language}/{sample.State}";
                            check(sample.Git.PushState == sample.State, context + " has the correct semantic status");
                            check(label.Text == sample.Git.PushLabel && label.Text.Length > 0, context + " retains a readable text label");
                            var expected = (SolidColorBrush)host.FindResource("Badge" + sample.Palette + "Surface");
                            check(((SolidColorBrush)badge.Background).Color == expected.Color, context + " uses the expected badge color through the actual grid template");
                            check(Contrast(((SolidColorBrush)label.Foreground).Color, expected.Color) >= 4.5, context + " text contrast meets 4.5:1");
                        }
                    }
                    finally { host.Close(); }
                }
                Loc.Initialize("tr");
                foreach (var project in new[] { Project("Flutter / Dart", "pubspec.yaml"), Project("Git", null) })
                {
                    typeof(MainWindow).GetMethod("ShowProjectDrawer", flags)!.Invoke(main, [project, false]);
                    var open = (Button)main.FindName("DrawerOpenButton");
                    check(open.Visibility == Visibility.Visible && open.IsEnabled && Equals(open.Content, Loc.Text("L439CC142CAA2")),
                        project.Kind + " has an enabled Open project action, including folder-only projects");
                }
            }
            finally { main.Close(); }
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static double Contrast(Color first, Color second)
    {
        static double Channel(byte value) => value / 255d <= .04045 ? value / 255d / 12.92 : Math.Pow((value / 255d + .055) / 1.055, 2.4);
        static double Light(Color color) => .2126 * Channel(color.R) + .7152 * Channel(color.G) + .0722 * Channel(color.B);
        double a = Light(first), b = Light(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }
}
