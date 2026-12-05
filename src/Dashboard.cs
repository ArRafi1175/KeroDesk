using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using WpfListBox = System.Windows.Controls.ListBox;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        readonly Random random = new Random();
        StackPanel page;
        TextBlock focusReadout;
        TextBlock gameReadout;
        Button[] moveButtons;
        Round round;
        DateTime lastTick;
        string activePage;
        bool dark
        {
            get { return profile.FollowWindowsTheme ? UsesDarkWindowsTheme() : profile.Dark; }
            set { profile.FollowWindowsTheme = false; profile.Dark = value; }
        }
        string gameResult;
        int matchTarget;
        int matchWins;
        int matchLosses;
        bool matchEnded;

        SolidColorBrush Paper { get { return Brush(dark ? "#282D26" : "#F4EFDF"); } }
        SolidColorBrush InkColor { get { return Brush(dark ? "#F4EFDF" : "#292D27"); } }

        void OpenDashboard()
        {
            if (dashboard != null)
            {
                if (dashboard.WindowState == WindowState.Minimized) dashboard.WindowState = WindowState.Normal;
                dashboard.Activate();
                return;
            }

            dashboard = new Window
            {
                Title = "KeroDesk", Width = 850, Height = 590, MinWidth = 590, MinHeight = 440,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14
            };
            dashboard.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs args)
            {
                int number = (int)args.Key - (int)System.Windows.Input.Key.D1;
                if (activePage != "Play" || args.IsRepeat || number < 0 || number > 2) return;
                FinishRound((Move)number);
                args.Handled = true;
            };
            dashboard.Closed += delegate
            {
                if (endGame != null) { endGame(); endGame = null; }
                StopCamera(null);
                CancelGestureRound();
                round = null;
                StopChat();
                dashboard = null;
                page = null;
                focusReadout = gameReadout = null;
                moveButtons = null;
            };
            Layout("Home");
            dashboard.Show();
        }

        void Layout(string destination)
        {
            if (endGame != null) { endGame(); endGame = null; }
            if ((activePage == "Play" || activePage == "Gestures") && destination != activePage)
            {
                StopCamera(null);
                CancelGestureRound();
                round = null;
            }
            if (activePage == "Chat" && destination != "Chat") StopChat();
            activePage = destination;
            dashboard.Background = Paper;
            dashboard.Foreground = InkColor;
            var shell = new DockPanel { Background = Paper };
            var rail = new StackPanel { Width = 173, Background = Brush("#292D27") };
            var navigation = new ScrollViewer { Content = rail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            DockPanel.SetDock(navigation, Dock.Left);
            shell.Children.Add(navigation);
            rail.Children.Add(new TextBlock
            {
                Text = "KeroDesk", FontFamily = new FontFamily("Georgia"), FontSize = 26,
                Margin = new Thickness(18, 24, 8, 24), Foreground = Brush("#F4EFDF")
            });
            foreach (string tab in new[] { "Home", "Tasks", "Calendar", "Focus", "Play", "Games", "Wardrobe", "Achievements", "Statistics", "Chat", "Tools", "Animation", "Settings", "About" })
            {
                string name = tab;
                var link = ButtonFor(tab, delegate { Layout(name); });
                link.HorizontalContentAlignment = HorizontalAlignment.Left;
                link.Margin = new Thickness(13, 1, 13, 2);
                link.MinHeight = 27;
                link.Padding = new Thickness(12, 2, 9, 2);
                link.Background = Brush(tab == destination ? "#B5C99A" : "#292D27");
                link.Foreground = Brush(tab == destination ? "#292D27" : "#F4EFDF");
                link.BorderBrush = link.Background;
                rail.Children.Add(link);
            }
            page = new StackPanel { Margin = new Thickness(32, 28, 32, 25) };
            shell.Children.Add(new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            dashboard.Content = shell;
            focusReadout = gameReadout = null;
            moveButtons = null;
            switch (destination)
            {
                case "Home": Home(); break;
                case "Welcome": Welcome(); break;
                case "Wardrobe": Wardrobe(); break;
                case "Achievements": Achievements(); break;
                case "Statistics": Statistics(); break;
                case "Tools": Tools(); break;
                case "Chat": Chat(); break;
                case "Tasks": Tasks(); break;
                case "Calendar": Calendar(); break;
                case "Focus": Focus(); break;
                case "Play": Play(); break;
                case "Games": Games(); break;
                case "Gestures": GestureGame(); break;
                case "Animation": Animation(); break;
                case "Settings": Settings(); break;
                case "About":
                    Heading("About KeroDesk");
                    Copy("A little frog. A little chaos. A lot of company.");
                    Copy("Version 0.4.2. Tasks and settings stay on this PC. KeroDesk must be running to show reminders.");
                    if (System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceInfo("KeroDesk.Licenses.zip") != null)
                        ActionButton("Save third-party notices", SaveNotices);
                    Copy("See the project documentation for build instructions and the verification report.");
                    break;
            }
        }

        void Heading(string text)
        {
            var title = Copy(text, 37);
            title.FontFamily = new FontFamily("Georgia");
            title.Margin = new Thickness(0, 0, 0, 14);
        }

        TextBlock Copy(string text, int size = 14)
        {
            var block = new TextBlock
            {
                Text = text, FontSize = size, Foreground = InkColor, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 9)
            };
            page.Children.Add(block);
            return block;
        }

        Button ButtonFor(string text, Action click)
        {
            var button = new Button
            {
                Content = text, Padding = new Thickness(13, 5, 13, 5), MinHeight = 34,
                Margin = new Thickness(0, 3, 8, 8), Background = Brush("#B5C99A"),
                Foreground = Brush("#292D27"), BorderBrush = Brush("#647D43")
            };
            button.Click += delegate { click(); };
            return button;
        }

        void ActionButton(string text, Action click)
        {
            var button = ButtonFor(text, click);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(button);
        }

        TextBox Input(string label, string value = "")
        {
            Copy(label);
            var input = new TextBox { Text = value, Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetName(input, label);
            page.Children.Add(input);
            return input;
        }

        void Home()
        {
            Heading(string.IsNullOrWhiteSpace(profile.Name) ? "Hello from the pond" : "Hello, " + profile.Name);
            var hero = new DockPanel
            {
                LastChildFill = true, Background = Brush(dark ? "#353E2E" : "#DFE7CF"),
                Margin = new Thickness(0, 4, 0, 20)
            };
            var art = new Character { Width = 160, Height = 232, Margin = new Thickness(10), Still = true, Outfit = profile.Outfit, Glasses = profile.Glasses };
            DockPanel.SetDock(art, Dock.Right);
            hero.Children.Add(art);
            hero.Children.Add(new TextBlock
            {
                Text = "I'm Kero-chan. Apparently, I live here now.",
                Foreground = InkColor, FontFamily = new FontFamily("Georgia"), FontSize = 25,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18)
            });
            page.Children.Add(hero);
            Copy("Companion level " + Level + "  ·  " + actor.Expression);
            int outstanding = profile.Tasks.Count(task => !task.Done);
            Copy(outstanding == 0 ? "You're all caught up." : outstanding + (outstanding == 1 ? " open task" : " open tasks"), 17);
            var actions = new WrapPanel();
            actions.Children.Add(ButtonFor("Open tasks", delegate { Layout("Tasks"); }));
            actions.Children.Add(ButtonFor("Start a focus session", delegate { Layout("Focus"); }));
            actions.Children.Add(ButtonFor("Challenge Kero-chan", delegate { Layout("Play"); }));
            page.Children.Add(actions);
        }

        void Play()
        {
            Heading("Rock Paper Scissors");
            Copy("Choose a move with the camera, buttons, or keys 1–3 after the countdown.");
            Copy("You " + profile.Wins + "  ·  Kero-chan " + profile.Losses + "  ·  Draws " + profile.Draws);
            var format = Choices("Match", MatchName(), "Endless", "Best of 3", "Best of 5", "Best of 7");
            format.IsEnabled = round == null && !reviewingCamera;
            format.SelectionChanged += delegate
            {
                matchTarget = format.SelectedIndex == 0 ? 0 : format.SelectedIndex + 1;
                matchWins = matchLosses = 0;
                matchEnded = false;
                gameResult = null;
                Layout("Play");
            };
            if (matchTarget > 0)
                Copy("Match score  ·  You " + matchWins + "  ·  Kero-chan " + matchLosses + "  ·  First to " + matchTarget);
            gameReadout = Copy(gameResult ?? "Ready when you are.", 23);
            startRoundButton = ButtonFor("Start round", delegate
            {
                if (round != null || (camera != null && !cameraReady) || (reviewingCamera && !CameraPreviewAvailable())) return;
                if (matchEnded)
                {
                    matchWins = matchLosses = 0;
                    matchEnded = false;
                }
                format.IsEnabled = false;
                cameraDeadline = default(DateTime);
                cameraArmed = false;
                round = new Round((Move)random.Next(3), DateTime.UtcNow.AddSeconds(3));
                UpdateGame(DateTime.UtcNow);
                Say("Rock, paper, scissors…");
                StartMotion("Ready");
            });
            startRoundButton.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(startRoundButton);
            var actions = new WrapPanel();
            moveButtons = new Button[3];
            foreach (Move move in Enum.GetValues(typeof(Move)))
            {
                Move selected = move;
                var button = ButtonFor(move.ToString(), delegate { FinishRound(selected); });
                moveButtons[(int)move] = button;
                actions.Children.Add(button);
            }
            page.Children.Add(actions);
            CameraControls();
            CameraReviewControls();
            ActionButton("More games", delegate { Layout("Games"); });
            UpdateGame(DateTime.UtcNow);
        }

        void FinishRound(Move move, bool cameraInput = false)
        {
            DateTime now = DateTime.UtcNow;
            if (round == null || now < round.RevealAt || (reviewingCamera && (!cameraInput || !CameraPreviewAvailable()))) return;
            int result = round.Finish(move, now);
            Move opponent = round.Opponent;
            gameResult = "You played " + move + ". Kero-chan played " + round.Opponent + ". " +
                (result > 0 ? "You win!" : result < 0 ? "Kero-chan wins!" : "It's a draw.");
            round = null;
            cameraArmed = false;
            if (camera != null) camera.Arm(0);
            if (reviewingCamera) { ReviewResult(move, opponent, result, now); return; }
            if (result > 0)
            {
                profile.Wins++; matchWins++;
                PlaySound("win");
                profile.WinStreak++;
                profile.BestStreak = Math.Max(profile.WinStreak, profile.BestStreak);
                actor.Expression = "Annoyed";
                Say(profile.WinStreak >= 3 ? "Three in a row? This pond is rigged." : "That doesn't count. Again!");
            }
            else if (result < 0)
            {
                profile.Losses++; matchLosses++;
                PlaySound("loss");
                profile.WinStreak = 0;
                actor.Expression = "Happy";
                Say("Ha! I knew you'd pick that.");
            }
            else
            {
                profile.Draws++;
                Say("Suspicious. Very suspicious.");
            }
            StartMotion(opponent.ToString());
            if (matchTarget > 0 && Math.Max(matchWins, matchLosses) >= matchTarget)
            {
                matchEnded = true;
                gameResult += matchWins > matchLosses ? "  Match won." : "  Kero-chan wins the match.";
            }
            RecordGame("Rock Paper Scissors", result > 0 ? "Win" : result < 0 ? "Loss" : "Draw", move + " vs " + opponent);
            Save();
            if (dashboard != null && activePage == "Play") Layout("Play");
        }

        string MatchName()
        {
            return matchTarget == 0 ? "Endless" : "Best of " + (matchTarget * 2 - 1);
        }

        void UpdateGame(DateTime now)
        {
            if (gameReadout == null) return;
            bool ready = round != null && now >= round.RevealAt;
            UpdateCamera(now, ready);
            if (beginCameraReview != null) beginCameraReview.IsEnabled = round == null && cameraReady && CameraPreviewAvailable();
            if (startRoundButton != null) startRoundButton.IsEnabled = round == null && (camera == null || cameraReady) && (!reviewingCamera || CameraPreviewAvailable());
            if (round != null)
            {
                string next = ready ? (reviewingCamera ? ReviewPrompt() : "Show your move!") :
                    Math.Ceiling((round.RevealAt - now).TotalSeconds).ToString(CultureInfo.InvariantCulture);
                if (gameReadout.Text != next)
                {
                    gameReadout.Text = next;
                    if (!ready) PlaySound("count");
                }
            }
            if (moveButtons != null)
                foreach (var button in moveButtons) button.IsEnabled = ready && !reviewingCamera;
        }

        void Animation()
        {
            Heading("Animation playground");
            var host = preview.Parent as Panel;
            if (host != null) host.Children.Remove(preview);
            preview.Height = 240;
            page.Children.Add(preview);
            var expressions = Choices("Expression", preview.Expression, Character.Expressions);
            expressions.SelectionChanged += delegate { actor.Expression = preview.Expression = (string)expressions.SelectedItem; };
            var motions = Choices("Motion", "Idle", "Idle", "Wave", "Hop", "Walk", "Run", "Sit", "Dance", "Stretch", "Sleep",
                "Wake", "Read", "Study", "Laptop", "Snack", "Drink", "Bubbles", "Clap", "Celebrate", "Fall",
                "Lift preview", "Swing legs", "Look around", "Yawn", "Point", "Facepalm", "Cry", "Rock", "Paper", "Scissors",
                "Toy time", "Polish", "Ladder", "Listening", "Pond walk", "Frog hop", "Pond visitor", "Watch along");
            motions.SelectionChanged += delegate { StartMotion((string)motions.SelectedItem); };
            ActionButton("Replay motion", delegate { StartMotion((string)motions.SelectedItem); });
            Copy("Pose controls", 21);
            var joints = (RigJoint[])Enum.GetValues(typeof(RigJoint));
            var names = joints.Select(joint => System.Text.RegularExpressions.Regex.Replace(joint.ToString(), "(?<!^)([A-Z])", " $1")).ToArray();
            var control = Choices("Joint or facial control", names[0], names);
            var posing = new Slider { Minimum = -28, Maximum = 28, TickFrequency = 1, IsSnapToTickEnabled = true };
            System.Windows.Automation.AutomationProperties.SetName(posing, "Selected joint amount");
            page.Children.Add(posing);
            var values = new double[joints.Length];
            bool selecting = false;
            control.SelectionChanged += delegate
            {
                int index = control.SelectedIndex;
                if (index < 0) return;
                selecting = true;
                bool finger = joints[index] >= RigJoint.Thumb;
                posing.Minimum = finger ? 0 : -28;
                posing.Maximum = finger ? 100 : 28;
                posing.Value = values[index];
                selecting = false;
            };
            posing.ValueChanged += delegate
            {
                int index = control.SelectedIndex;
                if (selecting || index < 0) return;
                preview.Motion = "Idle";
                values[index] = posing.Value;
                preview.SetJointOverride(joints[index], posing.Value);
            };
            ActionButton("Reset pose", delegate
            {
                Array.Clear(values, 0, values.Length);
                posing.Value = 0;
                preview.ClearJointOverrides();
            });
        }

        void Settings()
        {
            Heading("Settings");
            ToggleSetting("Idle scenes", profile.IdleScenes, value => profile.IdleScenes = value);
            ToggleSetting("Playful roasts", profile.IdleRoasts, value => profile.IdleRoasts = value);
            ToggleSetting("Music during the headphones scene", profile.IdleMusicAudio, value => profile.IdleMusicAudio = value);
            ToggleSetting("Watch along with PotPlayer and YouTube", profile.WatchAlong, value => profile.WatchAlong = value);
            Copy("Watch-along uses the foreground app and window title. It does not read the video.");
            var name = Input("Your name", profile.Name);
            name.TextChanged += delegate { profile.Name = name.Text; };
            ActionButton("Save name", delegate { Save(); Say("Got it!"); });
            SliderSetting("Companion height", 170, 420, profile.Size, delegate(double value) { profile.Size = value; });
            SliderSetting("Companion opacity", .3, 1, profile.Opacity, delegate(double value) { profile.Opacity = value; });
            ToggleSetting("Reduce motion", profile.Still, delegate(bool value) { profile.Still = value; });
            ToggleSetting("Always on top", profile.Topmost, delegate(bool value) { profile.Topmost = value; });
            ActionButton(dark ? "Switch to light theme" : "Switch to dark theme", delegate { dark = !dark; Save(); Layout("Settings"); });
            ToggleSetting("Follow Windows theme", profile.FollowWindowsTheme, delegate(bool value)
            { profile.Dark = dark; profile.FollowWindowsTheme = value; Save(); Dispatcher.BeginInvoke(new Action(delegate { Layout("Settings"); })); });
            ActionButton("Return to bottom left", delegate
            {
                Place(double.NaN, double.NaN);
                profile.X = profile.Y = double.NaN;
                Save();
            });
            if (hotkey) Copy("Ctrl + Alt + K shows or hides Kero-chan.");
            AdvancedSettings();
        }

        void SliderSetting(string label, double min, double max, double value, Action<double> changed)
        {
            Copy(label);
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, Margin = new Thickness(0, 3, 0, 9) };
            AutomationProperties.SetName(slider, label);
            slider.ValueChanged += delegate { changed(slider.Value); ApplySettings(); Place(overlay.Left, overlay.Top); Save(); };
            page.Children.Add(slider);
        }

        void ToggleSetting(string label, bool value, Action<bool> changed)
        {
            var box = new CheckBox { Content = label, IsChecked = value, Foreground = InkColor, Margin = new Thickness(0, 4, 0, 7) };
            box.Click += delegate { changed(box.IsChecked == true); ApplySettings(); Save(); };
            page.Children.Add(box);
        }

        void Tick(object sender, EventArgs e)
        {
            var now = DateTime.UtcNow;
            double seconds = clock.Elapsed.TotalSeconds;
            if (seconds >= speechUntil) bubble.Visibility = Visibility.Collapsed;
            if (seconds - interaction >= 120 && actor.Expression == "Neutral") actor.Expression = "Sleepy";
            if (seconds - interaction >= 6 && actor.Expression == "Annoyed") actor.Expression = "Neutral";
            if (dragging && seconds - lastDragAt > .035) actor.DragLean *= .86;
            ObserveMediaWindow(seconds);
            ObserveIdleScene(seconds, now);
            bool playing = actor.IsActive(seconds) || preview.IsActive(seconds) && activePage == "Animation";
            bool previewing = activePage == "Animation" && dashboard != null;
            bool visible = overlay.IsVisible || previewing;
            int interval = 165;
            if (!visible || actor.Still) interval = round != null && gameReadout != null ? 125 : 500;
            else if (playing && actor.Motion == "Watch along" && actor.WatchSustained && !previewing)
                interval = actor.WatchFrameInterval(seconds);
            else if (playing) interval = systemBusy ? 33 : 15;
            else if (!systemBusy && overlay.IsMouseOver) interval = 32;
            else if (systemBusy) interval = 250;
            if (camera != null && interval > 125) interval = 125;
            if (frame.Interval.TotalMilliseconds != interval) frame.Interval = TimeSpan.FromMilliseconds(interval);
            actor.Time = preview.Time = seconds;
            if (overlay.IsVisible && actor.IsLoaded)
            {
                var cursor = actor.PointFromScreen(new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y));
                var point = actor.ArtPoint(cursor);
                var gaze = new Vector((point.X - 515) / 720, (point.Y - 380) / 780);
                double distance = gaze.Length;
                if (distance > 1) gaze /= distance;
                double attention = Math.Max(0, Math.Min(1, (3.2 - distance) / 2.2));
                actor.Gaze = actor.Still ? new Vector() : actor.Gaze * .38 + gaze * (attention * .62);
            }
            if (overlay.IsVisible) actor.RenderFrame();
            if (previewing) preview.RenderFrame();
            UpdateGame(now);
            UpdateGestures(now);
            if ((now - lastTick).Duration().TotalSeconds < 1) return;
            lastTick = now;
            UpdateFocus(now);
            CheckFocusIdle(now);
            if (!dragging && profile.FocusUntil != default(DateTime) && profile.FocusKind == "Focus" &&
                seconds - actor.MotionStart > 26 && !focusHidOverlay) StartMotion("Study");
            var due = profile.Tasks.Where(task => !task.Done && !task.Reminded && task.Due != default(DateTime) && task.ReminderTime <= now).ToList();
            UpdateDesktop(now);
            UpdateTools(now);
            if (due.Count == 0 || IsQuiet(now.ToLocalTime())) return;
            foreach (var task in due) task.Reminded = true;
            Save();
            string reminder = due.Count == 1 ? "Oi! Time for " + due[0].Title + "." : "Oi! " + due.Count + " tasks are due.";
            Say(reminder);
            PlaySound("notice");
            tray.ShowBalloonTip(5000, "KeroDesk reminder", reminder, System.Windows.Forms.ToolTipIcon.Info);
        }
    }
}
