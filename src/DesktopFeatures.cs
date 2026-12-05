using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        static readonly string[] Personalities = { "Chaotic", "Funny", "Sarcastic", "Sweet", "Calm", "Motivational", "Quiet" };
        static readonly string[] WellnessKinds = { "Water", "Break", "Rest eyes", "Stretch", "Stand up", "Lunch", "Bedtime" };
        const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        bool fullscreenHidOverlay;
        DateTime lastBatteryNotice;
        DateTime lastDesktopPoll;
        int greetingCount;
        bool systemBusy;
        ulong lastCpuIdle, lastCpuTicks;
        DateTime lastFocusActivity;
        int Level { get { return 1 + Math.Max(0, profile.Experience) / 40; } }

        string Greeting()
        {
            string[] lines;
            switch (profile.Personality)
            {
                case "Chaotic": lines = new[] { "I was told there would be snacks.", "The pond council has elected me.", "What if we played one more round?" }; break;
                case "Sarcastic": lines = new[] { "Ah, my favourite productivity hazard.", "Excellent. You interrupted absolutely nothing.", "Still here. Still judging the wallpaper." }; break;
                case "Sweet": lines = new[] { "I'm glad you're here.", "It's nice to share the quiet.", "You've got this. I'll be right here." }; break;
                case "Calm": lines = new[] { "Hello. Take your time.", "It's a slow day by the pond.", "Ready whenever you are." }; break;
                case "Motivational": lines = new[] { "One small task is a good place to start.", "A little progress still counts.", "Let's make the next five minutes count." }; break;
                case "Quiet": lines = new[] { "Hi.", "Hey there.", "Good to see you." }; break;
                default: lines = new[] { "I have been very busy doing absolutely nothing.", "The pond says hello.", "I can offer company. Snacks are your department." }; break;
            }
            if (greetingCount++ == 0)
            {
                int hour = DateTime.Now.Hour;
                string daypart = hour < 5 || hour >= 22 ? "Still up?" : hour < 12 ? "Good morning" :
                    hour < 18 ? "Good afternoon" : "Good evening";
                return daypart + (string.IsNullOrWhiteSpace(profile.Name) ? "." : ", " + profile.Name + ".") + " " + lines[random.Next(lines.Length)];
            }
            return lines[random.Next(lines.Length)];
        }

        bool IsQuiet(DateTime local)
        {
            if (profile.Quiet) return true;
            if (!profile.QuietHours || profile.QuietStart == profile.QuietEnd) return false;
            return profile.QuietStart < profile.QuietEnd
                ? local.Hour >= profile.QuietStart && local.Hour < profile.QuietEnd
                : local.Hour >= profile.QuietStart || local.Hour < profile.QuietEnd;
        }

        void Welcome()
        {
            Heading("Meet Kero-chan");
            Copy("Hi! I'm Kero-chan. Apparently, I live here now. Hope you don't mind!", 19);
            var name = Input("Your name, optional", profile.Name);
            var personality = Choices("Kero-chan’s personality", profile.Personality, Personalities);
            SliderSetting("Companion height", 170, 420, profile.Size, delegate(double value) { profile.Size = value; });
            Copy("Drag me to move me, double-click to open this window, or right-click for quick actions.");
            Copy("The camera stays off until you turn it on in a game.");
            var startup = new System.Windows.Controls.CheckBox { Content = "Launch with Windows",
                Foreground = InkColor, Margin = new Thickness(0, 2, 0, 10) };
            var water = new System.Windows.Controls.CheckBox { Content = "Water reminder every hour",
                Foreground = InkColor, Margin = new Thickness(0, 2, 0, 10) };
            page.Children.Add(startup);
            page.Children.Add(water);
            Action finish = delegate
            {
                profile.Name = name.Text.Trim();
                profile.Personality = (string)personality.SelectedItem;
                if (startup.IsChecked == true) SetStartup(true);
                if (water.IsChecked == true && !profile.Wellness.Any(item => item.Kind == "Water"))
                    profile.Wellness.Add(new WellnessReminder { Kind = "Water", Minutes = 60, Due = DateTime.UtcNow.AddHours(1) });
                profile.FirstRun = false;
                Save();
            };
            ActionButton("Meet me on the desktop", delegate { finish(); dashboard.Close(); Greet(); });
            ActionButton("Try Rock Paper Scissors", delegate { finish(); Layout("Play"); });
            ActionButton("Skip setup", delegate { profile.FirstRun = false; Save(); Layout("Home"); });
        }

        void Wardrobe()
        {
            Heading("Wardrobe");
            var outfit = new Character { Height = 225, Still = true, Outfit = ActiveOutfit(), Glasses = profile.Glasses };
            page.Children.Add(outfit);
            Copy("Companion level " + Level);
            ActionButton("Moss hoodie", delegate { profile.Outfit = "Moss"; ApplySettings(); Save(); Layout("Wardrobe"); });
            if (Level >= 2) ActionButton("Berry hoodie", delegate { profile.Outfit = "Berry"; ApplySettings(); Save(); Layout("Wardrobe"); });
            else Copy("Berry hoodie unlocks at level 2.");
            if (Level >= 3) ActionButton("Blue rain hoodie", delegate { profile.Outfit = "Rain"; ApplySettings(); Save(); Layout("Wardrobe"); });
            else Copy("Blue rain hoodie unlocks at level 3.");
            foreach (var look in new[] { "Pajamas", "Study", "Witch", "Dino", "Winter", "Holiday", "Headset" })
            {
                string selected = look;
                int unlock = look == "Study" ? 1 : look == "Pajamas" ? 2 : 3;
                if (Level >= unlock)
                    ActionButton(look, delegate { profile.Outfit = selected; ApplySettings(); Save(); Layout("Wardrobe"); });
                else Copy(look + " unlocks at level " + unlock + ".");
            }
            ToggleSetting("Seasonal costumes and birthday hat", profile.SeasonalLooks, value => profile.SeasonalLooks = value);
            var birthday = Input("Birthday (MM-DD, optional)", profile.Birthday);
            var birthdayStatus = Copy("");
            ActionButton("Save birthday", delegate
            {
                string value = birthday.Text.Trim();
                DateTime parsed;
                if (value.Length > 0 && !DateTime.TryParseExact("2000-" + value, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out parsed))
                { birthdayStatus.Text = "Enter a month and day such as 04-09."; return; }
                profile.Birthday = value;
                ApplySettings();
                Save();
                birthdayStatus.Text = "Birthday preference saved.";
            });
            if (profile.FocusSessions > 0)
                ToggleSetting("Study glasses", profile.Glasses, delegate(bool value)
                { profile.Glasses = value; outfit.Glasses = value; outfit.InvalidateVisual(); ApplySettings(); Save(); });
            else Copy("Finish a focus session to unlock study glasses.");
        }

        void Achievements()
        {
            Heading("Achievements");
            Copy("Companion level " + Level + "  ·  " + profile.Experience + " XP", 21);
            Achievement("First Friend", "Earn your first XP.", profile.Experience > 0);
            Achievement("Rock Paper Scissors Champion", "Win ten rounds.", profile.Wins >= 10);
            Achievement("Focus Champion", "Complete five focus sessions.", profile.FocusSessions >= 5);
            Achievement("Productivity Master", "Complete ten tasks.", profile.Tasks.Count(task => task.Done) >= 10);
            Achievement("Best Buddies", "Reach level five.", Level >= 5);
        }

        void Achievement(string title, string rule, bool earned)
        {
            Copy(title + (earned ? "  ·  Earned" : ""), 18);
            if (!earned) Copy(rule);
        }

        void Statistics()
        {
            Heading("Statistics");
            Copy("Rock Paper Scissors", 20);
            Copy(profile.Wins + " wins  ·  " + profile.Losses + " losses  ·  " + profile.Draws + " draws");
            Copy("Current win streak " + profile.WinStreak + "  ·  Best win streak " + profile.BestStreak);
            Copy("Focus", 20);
            DateTime today = DateTime.Today;
            var days = new System.Collections.Generic.HashSet<DateTime>(profile.FocusHistory
                .Where(record => record.Kind == "Focus").Select(record => record.Ended.ToLocalTime().Date));
            int streak = 0;
            var day = days.Contains(today) ? today : today.AddDays(-1);
            while (days.Contains(day)) { streak++; day = day.AddDays(-1); }
            Copy(profile.FocusSessions + " sessions  ·  " + profile.FocusMinutes + " minutes  ·  " + streak + "-day streak");
            Copy("Recent games", 20);
            var history = profile.GameHistory.OrderByDescending(record => record.Played).Take(15)
                .Select(record => record.Played.ToLocalTime().ToString("g") + "  ·  " + record.Game + "  ·  " + record.Result +
                    "  ·  " + record.Details).ToArray();
            Copy(history.Length == 0 ? "Play a game to start your history." : string.Join(Environment.NewLine, history));
        }

        void AdvancedSettings()
        {
            Copy("Personality and reminders", 22);
            var choice = Choices("Personality", profile.Personality, Personalities);
            choice.SelectionChanged += delegate { profile.Personality = (string)choice.SelectedItem; Save(); };
            ToggleSetting("Mute sounds", profile.Mute, delegate(bool value) { profile.Mute = value; if (value) StopAmbient(); });
            ToggleSetting("Do not disturb", profile.Quiet, delegate(bool value) { profile.Quiet = value; });
            ToggleSetting("Enable quiet hours", profile.QuietHours, delegate(bool value) { profile.QuietHours = value; });
            var start = Input("Quiet hours start (0–23)", profile.QuietStart.ToString());
            var end = Input("Quiet hours end (0–23)", profile.QuietEnd.ToString());
            var frequency = Input("Minimum minutes between idle remarks (0 disables them)", profile.DialogueMinutes.ToString());
            var status = Copy("");
            ActionButton("Save reminder preferences", delegate
            {
                int first, last, minutes;
                if (!int.TryParse(start.Text, out first) || first < 0 || first > 23 ||
                    !int.TryParse(end.Text, out last) || last < 0 || last > 23 ||
                    !int.TryParse(frequency.Text, out minutes) || minutes < 0 || minutes > 240)
                { status.Text = "Use hours 0–23 and a frequency from 0–240 minutes."; return; }
                profile.QuietStart = first; profile.QuietEnd = last; profile.DialogueMinutes = minutes;
                Save();
                status.Text = "Preferences saved.";
            });
            var reminder = Choices("Wellness reminder", WellnessKinds[0], WellnessKinds);
            var repeat = Input("Repeat every N minutes (0 disables)", "0");
            ActionButton("Save wellness reminder", delegate
            {
                int minutes;
                if (!int.TryParse(repeat.Text, out minutes) || minutes < 0 || minutes > 1440)
                { status.Text = "Enter 0–1440 minutes."; return; }
                var kind = (string)reminder.SelectedItem;
                profile.Wellness.RemoveAll(item => item.Kind == kind);
                if (minutes > 0) profile.Wellness.Add(new WellnessReminder { Kind = kind, Minutes = minutes, Due = DateTime.UtcNow.AddMinutes(minutes) });
                status.Text = minutes == 0 ? kind + " reminder off." : kind + " reminder set.";
                Save();
            });
            Copy("Windows and privacy", 22);
            ToggleSetting("Launch with Windows", StartsWithWindows(), SetStartup);
            ToggleSetting("Battery and system load awareness", profile.SystemAwareness, delegate(bool value) { profile.SystemAwareness = value; });
            ToggleSetting("Hide in fullscreen apps", profile.HideFullscreen, delegate(bool value) { profile.HideFullscreen = value; });
            ToggleSetting("Disable camera features", profile.CameraDisabled, delegate(bool value) { profile.CameraDisabled = value; });
            ToggleSetting("Disable voice features", profile.VoiceDisabled, delegate(bool value) { profile.VoiceDisabled = value; });
            ActionButton("Export profile backup", ExportProfile);
            ActionButton("Import profile backup", ImportProfile);
            ActionButton("Reset companion preferences", delegate { ResetProfile(false); });
            ActionButton("Delete all KeroDesk data", delegate { ResetProfile(true); });
        }

        static bool UsesDarkWindowsTheme()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                return value is int && (int)value == 0;
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        bool StartsWithWindows()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupKey))
                    return key != null && key.GetValue("KeroDesk") != null;
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        void SetStartup(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(StartupKey))
                {
                    if (enabled)
                    {
                        string path = "\"" + Assembly.GetExecutingAssembly().Location + "\"";
                        if (path.Length > 260) throw new IOException();
                        key.SetValue("KeroDesk", path);
                    }
                    else key.DeleteValue("KeroDesk", false);
                }
            }
            catch (IOException) { MessageBox.Show(dashboard, "The Windows startup entry could not be updated.", "KeroDesk"); }
            catch (System.Security.SecurityException) { MessageBox.Show(dashboard, "Windows denied startup access.", "KeroDesk"); }
            catch (UnauthorizedAccessException) { MessageBox.Show(dashboard, "Windows denied startup access.", "KeroDesk"); }
        }

        void SaveNotices()
        {
            var dialog = new SaveFileDialog { FileName = "KeroDesk-third-party-notices.zip", Filter = "ZIP archive (*.zip)|*.zip" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("KeroDesk.Licenses.zip"))
                using (var output = File.Create(dialog.FileName)) source.CopyTo(output);
            }
            catch (IOException) { ReportSaveError(); }
            catch (UnauthorizedAccessException) { ReportSaveError(); }
        }

        void ExportProfile()
        {
            var dialog = new SaveFileDialog { FileName = "KeroDesk-profile.xml", Filter = "KeroDesk profile (*.xml)|*.xml" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                using (var output = File.Create(dialog.FileName))
                    new System.Xml.Serialization.XmlSerializer(typeof(Profile)).Serialize(output, profile);
            }
            catch (IOException) { ReportSaveError(); }
            catch (UnauthorizedAccessException) { ReportSaveError(); }
        }

        void ImportProfile()
        {
            var dialog = new OpenFileDialog { Filter = "KeroDesk profile (*.xml)|*.xml" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                Profile imported;
                using (var stream = File.OpenRead(dialog.FileName)) imported = Profile.Import(stream);
                if (MessageBox.Show(dashboard, "Replace the current profile with this backup? Camera and voice will stay disabled until you enable them.",
                    "KeroDesk", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                profile = imported;
                ApplySettings(); Place(profile.X, profile.Y);
                Save(); Layout("Settings");
            }
            catch (InvalidOperationException) { MessageBox.Show(dashboard, "This is not a readable KeroDesk profile.", "KeroDesk"); }
            catch (InvalidDataException) { MessageBox.Show(dashboard, "This is not a valid KeroDesk profile.", "KeroDesk"); }
            catch (IOException) { ReportSaveError(); }
            catch (UnauthorizedAccessException) { ReportSaveError(); }
        }

        void ResetProfile(bool delete)
        {
            if (MessageBox.Show(dashboard, delete ? "Delete your tasks, notes, history, settings, and local backups?" :
                "Reset Kero-chan’s appearance and behavior preferences?", "KeroDesk", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            if (delete)
            {
                try
                {
                    foreach (string file in new[] { "profile.xml.bak", "profile.xml.tmp", "profile.xml" })
                        File.Delete(Path.Combine(root, file));
                    if (StartsWithWindows()) SetStartup(false);
                    ForgetStoredCalendar();
                    profile = new Profile { FirstRun = false };
                }
                catch (IOException) { ReportSaveError(); return; }
                catch (UnauthorizedAccessException) { ReportSaveError(); return; }
            }
            else
            {
                var defaults = new Profile();
                profile.Outfit = defaults.Outfit; profile.Glasses = false;
                profile.Still = false; profile.Topmost = true;
                profile.Size = defaults.Size; profile.Opacity = defaults.Opacity;
                profile.X = profile.Y = double.NaN; profile.Personality = defaults.Personality;
                Save();
            }
            ApplySettings(); Place(profile.X, profile.Y); Layout("Settings");
        }

        void UpdateDesktop(DateTime now)
        {
            if (safeMode) return;
            if ((now - lastDesktopPoll).TotalSeconds >= 5)
            {
                lastDesktopPoll = now;
                systemBusy = profile.SystemAwareness && PollSystemLoad();
                if (!dragging && profile.HideFullscreen && IsFullscreen())
                {
                    if (overlay.IsVisible) { fullscreenHidOverlay = true; overlay.Hide(); }
                }
                else if (fullscreenHidOverlay)
                {
                    fullscreenHidOverlay = false;
                    if (!focusHidOverlay) overlay.Show();
                }
                ObserveMediaWindow();
                if (actor.Outfit != ActiveOutfit()) ApplySettings();
                if (profile.SystemAwareness && !IsQuiet(now.ToLocalTime()) && (now - lastBatteryNotice).TotalMinutes >= 20)
                {
                    var battery = Forms.SystemInformation.PowerStatus;
                    if (battery.PowerLineStatus == Forms.PowerLineStatus.Offline && battery.BatteryLifePercent <= .15)
                    { lastBatteryNotice = now; Say("We're running out of juice!"); }
                }
            }
            if (IsQuiet(now.ToLocalTime())) { StopAmbient(); return; }
            var due = profile.Wellness.Where(item => item.Minutes > 0 && item.Due <= now).ToArray();
            if (due.Length > 0)
            {
                string line = due.Length == 1 ? due[0].Kind + " break." : "Time for " + string.Join(", ", due.Select(item => item.Kind.ToLowerInvariant())) + ".";
                foreach (var item in due) item.Due = now.AddMinutes(Math.Min(1440, item.Minutes));
                Say(line);
                tray.ShowBalloonTip(3500, "KeroDesk", line, Forms.ToolTipIcon.Info);
                Save();
            }
            PickIdleScene(now);
        }

        bool PollSystemLoad()
        {
            NativeTime idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return false;
            ulong total = kernel.Value + user.Value;
            ulong elapsed = total - lastCpuTicks;
            ulong inactive = idle.Value - lastCpuIdle;
            lastCpuTicks = total;
            lastCpuIdle = idle.Value;
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            bool memoryBusy = GlobalMemoryStatusEx(ref memory) && memory.Load >= 90;
            return memoryBusy || (elapsed > 0 && inactive <= elapsed && 1.0 - inactive / (double)elapsed > .88);
        }

        void CheckFocusIdle(DateTime now)
        {
            if (!profile.InactivityPausesFocus || profile.FocusKind != "Focus" || profile.FocusUntil == default(DateTime))
            { lastFocusActivity = now; return; }
            var last = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            if (!GetLastInputInfo(ref last)) return;
            uint idle = unchecked((uint)Environment.TickCount - last.Tick);
            if (idle < 600000) { lastFocusActivity = now; return; }
            if (now - lastFocusActivity < TimeSpan.FromMinutes(10)) return;
            profile.FocusRemaining = Math.Max(1, (profile.FocusUntil - now).TotalSeconds);
            profile.FocusUntil = default(DateTime);
            StopAmbient();
            Save();
            if (!IsQuiet(now.ToLocalTime())) Say("I paused focus while you were away.");
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeTime { public uint Low, High; public ulong Value { get { return ((ulong)High << 32) | Low; } } }
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public uint Size, Tick; }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out NativeTime idle, out NativeTime kernel, out NativeTime user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);

        bool IsFullscreen()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground == handle ||
                (dashboard != null && foreground == new System.Windows.Interop.WindowInteropHelper(dashboard).Handle)) return false;
            NativeRect rect;
            if (!GetWindowRect(foreground, out rect)) return false;
            var screen = Forms.Screen.FromHandle(foreground);
            var own = Forms.Screen.FromHandle(handle);
            var area = screen.Bounds;
            return own.DeviceName == screen.DeviceName && rect.Left <= area.Left && rect.Top <= area.Top &&
                rect.Right >= area.Right && rect.Bottom >= area.Bottom &&
                foreground != GetShellWindow();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect bounds);
    }
}
