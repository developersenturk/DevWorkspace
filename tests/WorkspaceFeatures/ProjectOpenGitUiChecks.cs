using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DevExpress.Xpf.Core;
using DevWorkspace;

internal static class ProjectOpenGitUiChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "DevWorkspace-open-ui-" + Guid.NewGuid().ToString("N"));
        var (work, peer) = Task.Run(() => ProjectOpenGitChecks.PrepareAsync(root)).GetAwaiter().GetResult();
        ProjectEntry project = new("Example project", "", "Example", work, null, "Git", work, new(GitState.None));
        string original = File.ReadAllText(Path.Combine(work, "file.txt"));
        void Git(params string[] args) => Task.Run(() => ProjectOpenGitChecks.Git(work, args)).GetAwaiter().GetResult();
        bool? Show(Action<ProjectOpenGitWindow>? choose = null)
        {
            var window = new ProjectOpenGitWindow(project, default);
            Exception? failure = null;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
            DateTime deadline = DateTime.UtcNow.AddSeconds(20);
            timer.Tick += (_, _) =>
            {
                try
                {
                    if (DateTime.UtcNow >= deadline) throw new Exception("Opening dialog timed out");
                    if (((Button)window.FindName("ContinueButton")).Visibility != Visibility.Visible) return;
                    timer.Stop();
                    if (choose is null) throw new Exception("Unexpected choice for an up-to-date repository");
                    choose(window);
                }
                catch (Exception ex) { failure = ex; window.Close(); }
            };
            timer.Start();
            try
            {
                bool? result = window.ShowDialog();
                if (failure is not null) throw failure;
                return result;
            }
            finally { timer.Stop(); }
        }
        void Click(ProjectOpenGitWindow window, string name) =>
            ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try
        {
            foreach (string language in new[] { "tr", "en" })
            foreach (var theme in new[] { LightweightTheme.Win11Light, LightweightTheme.Win11Dark })
            {
                Loc.Initialize(language);
                Application.Current.Resources.MergedDictionaries.Add(Loc.CreateResources());
                App.ApplyTheme(theme);
                check(Show(window =>
                {
                    check(((TextBlock)window.FindName("Heading")).Text == Loc.Text("OpenGitIncomingTitle"), "Incoming warning is localized");
                    check(((Button)window.FindName("PullButton")).IsEnabled, "Clean incoming changes enable Pull and open");
                    check(Equals(((Button)window.FindName("ContinueButton")).Content, Loc.Text("OpenGitContinue")), "Continue action is localized");
                    check(((TextBlock)window.FindName("Summary")).Text.Contains("origin/team"), "Warning names the actual upstream");
                    Click(window, "ContinueButton");
                }) == true, theme.Name + "/" + language + " allows opening current files");
                check(File.ReadAllText(Path.Combine(work, "file.txt")) == original, "Continue leaves working files unchanged");
            }
            check(Show(window => window.Close()) == false, "Closing the warning cancels project opening");

            File.WriteAllText(Path.Combine(work, "file.txt"), "local edit\n");
            check(Show(window =>
            {
                check(!((Button)window.FindName("PullButton")).IsEnabled, "Dirty project disables Pull and open");
                check(((TextBlock)window.FindName("Detail")).Text.Length > 0, "Disabled pull explains why");
                window.Close();
            }) == false, "Dirty project may cancel opening");
            Git("restore", "file.txt");

            Git("remote", "set-url", "origin", Path.Combine(root, "missing.git"));
            check(Show(window =>
            {
                check(((TextBlock)window.FindName("Heading")).Text == Loc.Text("OpenGitUnverifiedTitle"), "Fetch failure is never presented as current");
                check(((Button)window.FindName("PullButton")).Visibility == Visibility.Collapsed, "Fetch failure hides Pull");
                check(((TextBlock)window.FindName("ErrorDetail")).Text.Length > 0, "Fetch error is visible");
                Click(window, "ContinueButton");
            }) == true, "Fetch failure allows explicit continuation");
            Git("remote", "set-url", "origin", Path.Combine(root, "remote.git"));

            check(Show(window => Click(window, "PullButton")) == true, "Successful pull permits project opening");
            check(File.ReadAllText(Path.Combine(work, "file.txt")) == "incoming\n", "Pull choice really updates working files");
            check(Show() == true, "Current project automatically opens after checking");
            Git("switch", "-c", "without-upstream");
            check(Show(window =>
            {
                check(!((Button)window.FindName("PullButton")).IsEnabled, "No tracking branch disables Pull");
                check(((TextBlock)window.FindName("Summary")).Text == Loc.Text("OpenGitNoTracking"), "Missing upstream is explained");
                window.Close();
            }) == false, "Untracked branch requires an explicit decision");
            Git("switch", "main");

            // Exercise the actual main-window opening path, cancelling before any editor can launch.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var main = new MainWindow();
            main.Loaded -= (RoutedEventHandler)typeof(MainWindow).GetMethod("OnLoaded", flags)!
                .CreateDelegate(typeof(RoutedEventHandler), main);
            main.ShowInTaskbar = false;
            main.Show();
            var open = typeof(MainWindow).GetMethods(flags).Single(method => method.Name == "OpenProjectAsync" && method.GetParameters().Length == 1);
            var cancel = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
            Exception? integrationFailure = null;
            DateTime integrationDeadline = DateTime.UtcNow.AddSeconds(20);
            cancel.Tick += (_, _) =>
            {
                try
                {
                    if (DateTime.UtcNow >= integrationDeadline) throw new Exception("Main opening path did not show the Git check");
                    var dialog = main.OwnedWindows.OfType<ProjectOpenGitWindow>().SingleOrDefault();
                    if (dialog is null) return;
                    check((bool)typeof(MainWindow).GetField("_openingProject", flags)!.GetValue(main)!, "Main opening waits for the Git check");
                    check(((Task)open.Invoke(main, [project])!).IsCompleted, "Repeated opening requests are ignored during the check");
                    cancel.Stop();
                    dialog.Close();
                }
                catch (Exception ex) { integrationFailure = ex; foreach (Window dialog in main.OwnedWindows) dialog.Close(); }
            };
            cancel.Start();
            try
            {
                ((Task)open.Invoke(main, [project])!).GetAwaiter().GetResult();
                if (integrationFailure is not null) throw integrationFailure;
                check(!(bool)typeof(MainWindow).GetField("_openingProject", flags)!.GetValue(main)!, "Cancel releases the opening guard");
            }
            finally { cancel.Stop(); main.Close(); }
        }
        finally { ProjectOpenGitChecks.Cleanup(root); }
    }
}
