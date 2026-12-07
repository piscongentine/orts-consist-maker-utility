// ORTS Consist Maker Utility - Help: report a bug as a GitHub issue, or send a suggestion by email (both with app / PC details).
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ConsistMaker
{
    public static class BugReport
    {
        public const string Email = "shwetpurwar0911@gmail.com";   // suggestions
        public const string Repo = "https://github.com/piscongentine/orts-consist-maker-utility";
        public static string IssuesUrl { get { return Repo + "/issues"; } }

        public static void OpenUrl(string url) { try { System.Diagnostics.Process.Start(url); } catch { } }

        static string ErrorLog { get { return Path.Combine(Settings.Dir, "error.log"); } }

        /// <summary>Headline lines of the most recent errors (one per error, no stack traces).</summary>
        public static string RecentErrors(int n)
        {
            try
            {
                if (!File.Exists(ErrorLog)) return "(none)";
                string[] lines;
                using (FileStream fs = new FileStream(ErrorLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader r = new StreamReader(fs))
                    lines = r.ReadToEnd().Split(new[] { Environment.NewLine, "\n" }, StringSplitOptions.None);
                var heads = lines.Where(l => l.Length > 20 && char.IsDigit(l[0]) && (l[2] == '-' || l[4] == '-')).Select(l => l.Length > 220 ? l.Substring(0, 220) + "…" : l).ToList();
                if (heads.Count == 0) return "(none)";
                return string.Join(Environment.NewLine, heads.Skip(Math.Max(0, heads.Count - n)));
            }
            catch { return "(could not read error.log)"; }
        }

        public static string Details(MainWindow main, string page)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("App: ORTS Consist Maker Utility v" + AppInfo.Version + " \"" + AppInfo.VersionName + "\"");
            b.AppendLine("Page: " + (page ?? "-"));
            b.AppendLine("Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64-bit" : " 32-bit") + "  ·  .NET " + Environment.Version);
            if (main != null && main.Lib != null)
                b.AppendLine("TRAINS: " + main.Lib.TrainsFolder + "  ·  " + main.Lib.Locos.Count() + " locos, " + main.Lib.Coaches.Count() + " coaches, " + main.Consists.Count + " consists");
            b.AppendLine("Screen: " + SystemParameters.PrimaryScreenWidth + "x" + SystemParameters.PrimaryScreenHeight);
            return b.ToString();
        }

        /// <summary>The report window: describe the problem, then send it as an email (opens the mail app) or copy it.</summary>
        public static void Open(MainWindow owner, string page)
        {
            Window w = new Window { Owner = owner, Title = "Report a bug or suggest an idea", Width = 680, Height = 660, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Theme.B("#0B1622"), Foreground = Brushes.White, ShowInTaskbar = false, ResizeMode = ResizeMode.CanResizeWithGrip };
            w.SourceInitialized += delegate { Theme.DarkTitle(w); };
            Grid g = new Grid { Margin = new Thickness(18) };
            for (int i = 0; i < 6; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 3 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            StackPanel head = new StackPanel();
            head.Children.Add(Theme.Title("Report a bug or suggest an idea"));
            head.Children.Add(Theme.Muted("Bugs: \"Report on GitHub\" opens a new issue at " + IssuesUrl + " with your app version, Windows version and the latest errors filled in (a free GitHub account is needed). Ideas and suggestions: \"Email a suggestion\" opens your mail app to " + Email + ". Nothing is sent until you press Submit / Send yourself."));
            g.Children.Add(head);
            TextBox what = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel f1 = Theme.Field("What happened? (or your idea)", what); f1.Margin = new Thickness(0, 14, 0, 0);
            Grid.SetRow(f1, 1); g.Children.Add(f1);
            TextBox steps = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 70, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel f2 = Theme.Field("Steps to make it happen again (optional)", steps);
            Grid.SetRow(f2, 2); g.Children.Add(f2);
            CheckBox incl = new CheckBox { Content = "Include app details and the latest errors (recommended)", IsChecked = true, Margin = new Thickness(0, 0, 0, 6) };
            TextBox det = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = Theme.MonoFont, FontSize = 11.5, Foreground = Theme.B("#9CC0D8") };
            det.Text = Details(owner, page) + Environment.NewLine + "Latest errors:" + Environment.NewLine + RecentErrors(6);
            DockPanel dp = new DockPanel();
            DockPanel.SetDock(incl, Dock.Top); dp.Children.Add(incl); dp.Children.Add(det);
            Grid.SetRow(dp, 3); g.Children.Add(dp);
            incl.Checked += delegate { det.IsEnabled = true; }; incl.Unchecked += delegate { det.IsEnabled = false; };
            TextBlock issuesLink = new TextBlock { Text = IssuesUrl, Foreground = Theme.B("#22D3FF"), FontSize = 12, Cursor = System.Windows.Input.Cursors.Hand, TextDecorations = TextDecorations.Underline, Margin = new Thickness(0, 6, 0, 0) };
            issuesLink.MouseLeftButtonUp += delegate { OpenUrl(IssuesUrl); };
            head.Children.Add(issuesLink);
            TextBlock note = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            Grid.SetRow(note, 4); g.Children.Add(note);

            Func<string> body = () =>
            {
                StringBuilder b = new StringBuilder();
                b.AppendLine("What happened:"); b.AppendLine(what.Text.Trim()); b.AppendLine();
                if (steps.Text.Trim().Length > 0) { b.AppendLine("Steps:"); b.AppendLine(steps.Text.Trim()); b.AppendLine(); }
                if (incl.IsChecked == true) { b.AppendLine("---"); b.AppendLine(det.Text); }
                return b.ToString();
            };
            Button gh = Theme.Btn("Report on GitHub", delegate
            {
                if (what.Text.Trim().Length == 0) { note.Text = "Please write a line about what happened first."; what.Focus(); return; }
                string first = what.Text.Trim().Split(new[] { Environment.NewLine, "\n" }, StringSplitOptions.None)[0].Trim();
                if (first.Length > 70) first = first.Substring(0, 70) + "…";
                string title = "Bug: " + first;
                string text = body();
                if (text.Length > 3500) text = text.Substring(0, 3500) + Environment.NewLine + "… (full report copied to the clipboard - paste it here)";
                try { Clipboard.SetText(body()); } catch { }
                OpenUrl(IssuesUrl + "/new?labels=bug&title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(text.Replace(Environment.NewLine, "\n")));
                note.Text = "Your browser should open a new GitHub issue with the report filled in: sign in and press Submit. The full report is also on the clipboard.";
            }, "Primary");
            Button send = Theme.Btn("Email a suggestion", delegate
            {
                if (what.Text.Trim().Length == 0) { note.Text = "Please write your idea first."; what.Focus(); return; }
                string subject = "Suggestion: ORTS Consist Maker Utility v" + AppInfo.Version;
                string text = body();
                if (text.Length > 1700) text = text.Substring(0, 1700) + Environment.NewLine + "… (full report copied to the clipboard - paste it here)";
                try { Clipboard.SetText(body()); } catch { }
                string url = "mailto:" + Email + "?subject=" + Uri.EscapeDataString(subject) + "&body=" + Uri.EscapeDataString(text.Replace("\r\n", "\n").Replace("\n", "\r\n"));
                try { System.Diagnostics.Process.Start(url); note.Text = "Your mail app should open with the report filled in. The full report is also on the clipboard. If no mail app opens, paste it into an email to " + Email + "."; }
                catch { note.Text = "No mail app is set up on this PC. The report is on the clipboard: paste it into an email to " + Email + " (for example in Gmail in your browser)."; }
            });
            Button copy = Theme.Btn("Copy report", delegate { try { Clipboard.SetText(body()); note.Text = "Copied. Paste it into an email to " + Email + "."; } catch { } });
            Button log = Theme.Btn("Open log folder", delegate { try { Directory.CreateDirectory(Settings.Dir); System.Diagnostics.Process.Start("explorer.exe", "\"" + Settings.Dir + "\""); } catch { } });
            Button close = Theme.Btn("Close", delegate { w.Close(); });
            StackPanel btns = Theme.Row(gh, send, copy, log, close); btns.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(btns, 5); g.Children.Add(btns);
            w.Content = g;
            w.Loaded += delegate { what.Focus(); };
            w.ShowDialog();
        }
    }
}
