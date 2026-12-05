using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        TextBlock focusSummary;
        bool hideDuringFocus;
        bool focusHidOverlay;
        bool focusChime = true;

        void Focus()
        {
            Heading("Focus");
            focusReadout = Copy("", 34);
            focusSummary = Copy("");
            var minutes = Input("Session length in minutes", profile.FocusLength.ToString());
            var shortBreak = Input("Short break in minutes", profile.ShortBreak.ToString());
            var longBreak = Input("Long break in minutes", profile.LongBreak.ToString());
            var goal = Input("Daily focus goal in minutes", profile.DailyFocusGoal.ToString());
            var status = Copy("");
            ToggleSetting("Hide Kero-chan during focus", hideDuringFocus, delegate(bool value) { hideDuringFocus = value; });
            ToggleSetting("Rain ambience during focus", profile.Ambient, delegate(bool value)
            {
                profile.Ambient = value;
                if (!value) StopAmbient();
                else if (profile.FocusUntil != default(DateTime) && profile.FocusKind == "Focus") PlayAmbient();
            });
            ToggleSetting("Pause focus after 10 minutes without input", profile.InactivityPausesFocus,
                delegate(bool value) { profile.InactivityPausesFocus = value; });
            ToggleSetting("Play completion chime", focusChime, delegate(bool value) { focusChime = value; });
            Func<bool> read = delegate
            {
                int work, shorter, longer, daily;
                if (!int.TryParse(minutes.Text, out work) || work < 1 || work > 180 ||
                    !int.TryParse(shortBreak.Text, out shorter) || shorter < 1 || shorter > 120 ||
                    !int.TryParse(longBreak.Text, out longer) || longer < 1 || longer > 120 ||
                    !int.TryParse(goal.Text, out daily) || daily < 1 || daily > 1440)
                {
                    status.Text = "Use 1–180 minutes for focus, 1–120 for breaks and 1–1440 for the daily goal.";
                    return false;
                }
                profile.FocusLength = work;
                profile.ShortBreak = shorter;
                profile.LongBreak = longer;
                profile.DailyFocusGoal = daily;
                return true;
            };
            Action<string> start = delegate(string kind)
            {
                DateTime now = DateTime.UtcNow;
                UpdateFocus(now);
                if (profile.FocusUntil != default(DateTime) || profile.FocusRemaining > 0)
                { status.Text = "Finish or cancel the current timer first."; return; }
                if (!read()) return;
                status.Text = "";
                profile.FocusKind = kind;
                profile.FocusPlanned = kind == "Short break" ? profile.ShortBreak :
                    kind == "Long break" ? profile.LongBreak : profile.FocusLength;
                profile.FocusUntil = now.AddMinutes(profile.FocusPlanned);
                if (kind == "Focus")
                {
                    if (hideDuringFocus && overlay.IsVisible) { focusHidOverlay = true; overlay.Hide(); }
                    else { Say("Study time. I'll keep you company."); StartMotion("Study"); }
                    PlayAmbient();
                }
                Save();
                UpdateFocus(now);
            };
            var actions = new WrapPanel();
            actions.Children.Add(ButtonFor("Start session", delegate { start("Focus"); }));
            actions.Children.Add(ButtonFor("Short break", delegate { start("Short break"); }));
            actions.Children.Add(ButtonFor("Long break", delegate { start("Long break"); }));
            actions.Children.Add(ButtonFor("Pause or resume", delegate
            {
                DateTime now = DateTime.UtcNow;
                UpdateFocus(now);
                if (profile.FocusUntil != default(DateTime))
                {
                    StopAmbient();
                    profile.FocusRemaining = (profile.FocusUntil - now).TotalSeconds;
                    profile.FocusUntil = default(DateTime);
                }
                else if (profile.FocusRemaining > 0)
                {
                    profile.FocusUntil = now.AddSeconds(profile.FocusRemaining);
                    if (profile.FocusKind == "Focus") PlayAmbient();
                    profile.FocusRemaining = 0;
                }
                Save();
                UpdateFocus(now);
            }));
            actions.Children.Add(ButtonFor("Cancel session", delegate
            {
                bool wasRunning = profile.FocusUntil != default(DateTime) || profile.FocusRemaining > 0;
                profile.FocusUntil = default(DateTime);
                profile.FocusRemaining = 0;
                RestoreFromFocus();
                Save();
                if (wasRunning) Say("We'll try again whenever you're ready.");
                UpdateFocus(DateTime.UtcNow);
            }));
            actions.Children.Add(ButtonFor("Save durations", delegate
            {
                if (!read()) return;
                Save();
                status.Text = "Focus settings saved.";
                UpdateFocus(DateTime.UtcNow);
            }));
            page.Children.Add(actions);
            Copy("Recent sessions", 19);
            var recent = Copy("");
            updateFocusHistory = delegate
            {
                string[] entries = profile.FocusHistory.OrderByDescending(record => record.Ended).Take(8)
                    .Select(record => record.Ended.ToLocalTime().ToString("g") + "  ·  " + record.Kind + "  ·  " +
                        record.Minutes + " min").ToArray();
                recent.Text = entries.Length == 0 ? "Completed sessions will appear here." : string.Join(Environment.NewLine, entries);
            };
            UpdateFocus(DateTime.UtcNow);
            updateFocusHistory();
        }

        Action updateFocusHistory;

        void RestoreFromFocus()
        {
            StopAmbient();
            if (focusHidOverlay && !overlay.IsVisible && !fullscreenHidOverlay) overlay.Show();
            focusHidOverlay = false;
        }

        void UpdateFocus(DateTime now)
        {
            if (profile.FocusUntil != default(DateTime) && now >= profile.FocusUntil)
            {
                var ended = profile.FocusUntil;
                profile.FocusUntil = default(DateTime);
                bool study = profile.FocusKind == "Focus";
                if (study)
                {
                    profile.FocusSessions++;
                    profile.FocusMinutes += profile.FocusPlanned;
                    profile.Experience += 12;
                }
                profile.FocusHistory.Add(new FocusRecord { Ended = ended, Minutes = profile.FocusPlanned, Kind = profile.FocusKind });
                RestoreFromFocus();
                Save();
                if (!IsQuiet(now.ToLocalTime()))
                {
                    Say(study ? "Focus session complete. Take a breather!" : "Break's over. Ready when you are.");
                    if (focusChime && !profile.Mute) PlaySound("notice");
                    if (study) StartMotion("Celebrate");
                }
                if (activePage == "Focus" && updateFocusHistory != null) updateFocusHistory();
            }
            if (focusReadout == null) return;
            int today = profile.FocusHistory.Where(record => record.Kind == "Focus" &&
                record.Ended.ToLocalTime().Date == now.ToLocalTime().Date).Sum(record => record.Minutes);
            focusSummary.Text = today + " of " + profile.DailyFocusGoal + " minutes today  ·  " +
                profile.FocusSessions + (profile.FocusSessions == 1 ? " completed session" : " completed sessions");
            if (profile.FocusUntil == default(DateTime) && profile.FocusRemaining == 0)
            { focusReadout.Text = "Ready to focus"; return; }
            double remaining = profile.FocusUntil == default(DateTime) ? profile.FocusRemaining : (profile.FocusUntil - now).TotalSeconds;
            focusReadout.Text = profile.FocusKind + "  ·  " +
                TimeSpan.FromSeconds(Math.Ceiling(remaining)).ToString(@"hh\:mm\:ss") +
                (profile.FocusRemaining > 0 ? "  ·  Paused" : "");
        }
    }
}
