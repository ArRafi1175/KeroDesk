using System;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        readonly Stopwatch stopwatch = new Stopwatch();
        DateTime quickCountdown;
        TextBlock quickClock, quickTimer;

        void Tools()
        {
            Heading("Quick tools");
            Copy("Notes and goals", 21);
            var notes = Input("Quick notes", profile.Notes);
            notes.AcceptsReturn = true; notes.MinHeight = 72;
            var goal = Input("Personal goal", profile.Goal);
            ActionButton("Save notes and goal", delegate { profile.Notes = notes.Text; profile.Goal = goal.Text; Save(); });
            ActionButton("Pop out a sticky note", delegate
            {
                var sticky = new Window { Owner = dashboard, Title = "KeroDesk note", Width = 340, Height = 245,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Paper, Foreground = InkColor };
                var dock = new DockPanel();
                var note = new TextBox { Text = notes.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                AutomationProperties.SetName(note, "Sticky note");
                var save = ButtonFor("Save note", delegate { notes.Text = profile.Notes = note.Text; Save(); sticky.Close(); });
                DockPanel.SetDock(save, Dock.Bottom);
                dock.Children.Add(save);
                dock.Children.Add(note);
                sticky.Content = dock;
                sticky.Show();
            });
            ActionButton("Open today’s checklist", delegate { taskFilter = "Today"; Layout("Tasks"); });
            Copy(DateTime.Now.ToString("F"));
            Copy("Timers", 21);
            quickClock = Copy(stopwatch.Elapsed.ToString(@"hh\:mm\:ss"), 21);
            var watches = new WrapPanel();
            watches.Children.Add(ButtonFor("Start or pause stopwatch", delegate { if (stopwatch.IsRunning) stopwatch.Stop(); else stopwatch.Start(); }));
            watches.Children.Add(ButtonFor("Reset stopwatch", stopwatch.Reset));
            page.Children.Add(watches);
            var amount = Input("Countdown in minutes, 1–180", "5");
            quickTimer = Copy("");
            ActionButton("Start countdown", delegate
            {
                int minutes;
                if (!int.TryParse(amount.Text, out minutes) || minutes < 1 || minutes > 180)
                { quickTimer.Text = "Use a duration from 1 to 180 minutes."; return; }
                quickCountdown = DateTime.UtcNow.AddMinutes(minutes);
                UpdateTools(DateTime.UtcNow);
            });
            ActionButton("Cancel countdown", delegate { quickCountdown = default(DateTime); quickTimer.Text = ""; });
            Copy("Calculator and decisions", 21);
            var expression = Input("Calculation, e.g. (2 + 3) * 4");
            var answer = Copy("");
            ActionButton("Calculate", delegate
            {
                decimal result;
                answer.Text = Calculate(expression.Text, out result) ? result.ToString(CultureInfo.CurrentCulture) :
                    "Use numbers, parentheses, and +, −, *, / or %.";
            });
            var options = Input("Decision options, comma separated");
            ActionButton("Pick an option", delegate
            {
                var values = options.Text.Split(',').Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();
                answer.Text = values.Length == 0 ? "Enter at least one choice." : values[random.Next(values.Length)];
            });
            Copy("Bookmarks and shortcuts", 21);
            var saved = new ListBox { MinHeight = 50, MaxHeight = 120, ItemsSource = profile.Shortcuts.ToArray() };
            AutomationProperties.SetName(saved, "Configured shortcuts");
            page.Children.Add(saved);
            var name = Input("Shortcut name");
            var url = Input("Website URL for a bookmark");
            var shortcutStatus = Copy("");
            Action<string, bool> add = delegate(string target, bool website)
            {
                if (string.IsNullOrWhiteSpace(name.Text)) { shortcutStatus.Text = "Enter a shortcut name."; return; }
                var item = new Shortcut { Name = name.Text.Trim(), Target = target, IsWebsite = website };
                profile.Shortcuts.Add(item);
                saved.ItemsSource = profile.Shortcuts.ToArray();
                saved.SelectedItem = item;
                Save();
                shortcutStatus.Text = "Shortcut saved.";
            };
            var buttons = new WrapPanel();
            buttons.Children.Add(ButtonFor("Add website", delegate
            {
                Uri uri;
                if (!HttpUri(url.Text.Trim(), out uri)) { shortcutStatus.Text = "Enter an HTTP or HTTPS website address."; return; }
                add(uri.AbsoluteUri, true);
            }));
            buttons.Children.Add(ButtonFor("Add application", delegate
            {
                var dialog = new OpenFileDialog { Filter = "Windows app (*.exe)|*.exe" };
                if (dialog.ShowDialog(dashboard) == true) add(dialog.FileName, false);
            }));
            buttons.Children.Add(ButtonFor("Add folder", delegate
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) add(dialog.SelectedPath, false);
            }));
            buttons.Children.Add(ButtonFor("Open selected", delegate
            {
                var item = saved.SelectedItem as Shortcut;
                if (item == null) { shortcutStatus.Text = "Select a saved shortcut."; return; }
                if (!OpenShortcut(item)) shortcutStatus.Text = "The shortcut could not be opened.";
            }));
            buttons.Children.Add(ButtonFor("Remove selected", delegate
            {
                var item = saved.SelectedItem as Shortcut;
                if (item == null) return;
                profile.Shortcuts.Remove(item);
                saved.ItemsSource = profile.Shortcuts.ToArray();
                Save();
            }));
            page.Children.Add(buttons);
            var query = Input("Search the web");
            ActionButton("Open search in browser", delegate
            {
                if (!string.IsNullOrWhiteSpace(query.Text))
                    OpenShortcut(new Shortcut { IsWebsite = true, Target = "https://www.google.com/search?q=" + Uri.EscapeDataString(query.Text.Trim().Substring(0, Math.Min(query.Text.Trim().Length, 500))) });
            });
        }

        void UpdateTools(DateTime now)
        {
            if (quickCountdown != default(DateTime) && now >= quickCountdown)
            {
                quickCountdown = default(DateTime);
                if (quickTimer != null) quickTimer.Text = "Countdown complete.";
                if (!IsQuiet(now.ToLocalTime())) Say("Time's up!");
            }
            if (activePage != "Tools" || dashboard == null) return;
            if (quickClock != null) quickClock.Text = stopwatch.Elapsed.ToString(@"hh\:mm\:ss");
            if (quickTimer != null && quickCountdown > now)
                quickTimer.Text = "Countdown  ·  " + (quickCountdown - now).ToString(@"hh\:mm\:ss");
        }

        internal static bool Calculate(string text, out decimal value)
        {
            value = 0;
            string formula = (text ?? "").Replace('−', '-');
            if (formula.Length < 1 || formula.Length > 120 || !Regex.IsMatch(formula, @"^[0-9. +*/%()\-]+$")) return false;
            try
            {
                using (var table = new DataTable { Locale = CultureInfo.InvariantCulture })
                    value = Convert.ToDecimal(table.Compute(formula, ""), CultureInfo.InvariantCulture);
                return true;
            }
            catch (EvaluateException) { return false; }
            catch (SyntaxErrorException) { return false; }
            catch (OverflowException) { return false; }
            catch (DivideByZeroException) { return false; }
            catch (FormatException) { return false; }
        }

        static bool HttpUri(string value, out Uri uri)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        static bool OpenShortcut(Shortcut item)
        {
            if (string.IsNullOrWhiteSpace(item.Target)) return false;
            string target = item.Target;
            if (item.IsWebsite)
            {
                Uri uri;
                if (!HttpUri(target, out uri)) return false;
                target = uri.AbsoluteUri;
            }
            else if (!Directory.Exists(target) &&
                (!string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target)))
                return false;
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); return true; }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }
    }
}
