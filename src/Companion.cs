using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("KeroDesk")]
[assembly: AssemblyProduct("KeroDesk")]
[assembly: AssemblyCompany("KeroDesk")]
[assembly: AssemblyVersion("0.4.1.0")]
[assembly: AssemblyFileVersion("0.4.1.0")]

namespace KeroDesk
{
    internal sealed partial class Companion : Application
    {
        readonly string root;
        readonly bool safeMode;
        Profile profile;
        readonly Window overlay;
        readonly Character actor = new Character();
        readonly Character preview = new Character();
        readonly TextBlock speech = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly Border bubble;
        readonly Forms.NotifyIcon tray;
        readonly DispatcherTimer frame = new DispatcherTimer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        Window dashboard;
        IntPtr handle;
        bool hotkey;
        double speechUntil;
        double interaction;
        double lastClick;
        Point? down;
        Point origin;
        bool dragging;
        Point lastDragPoint;
        double lastDragAt;

        [STAThread]
        static void Main(string[] args)
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
            if (Array.IndexOf(args, "--self-test") >= 0)
            {
                Environment.ExitCode = Checks.Run();
                return;
            }
            bool isNew;
            bool diagnostics = Array.IndexOf(args, "--smoke-test") >= 0 || Array.IndexOf(args, "--camera-smoke") >= 0 || Array.IndexOf(args, "--benchmark") >= 0;
            string instanceName = diagnostics ? @"Local\KeroDesk.Test." + Guid.NewGuid().ToString("N") : @"Local\KeroDesk.Companion";
            using (var instance = new Mutex(true, instanceName, out isNew))
            {
                if (!isNew) return;
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeroDesk");
                int smokeIndex = Array.IndexOf(args, "--smoke-test");
                bool smoke = smokeIndex >= 0;
                int cameraSmokeIndex = Array.IndexOf(args, "--camera-smoke");
                if (smoke || cameraSmokeIndex >= 0 || Array.IndexOf(args, "--benchmark") >= 0) root = Path.Combine(Path.GetTempPath(), "KeroDesk-smoke-" + Guid.NewGuid().ToString("N"));
                var app = new Companion(root, Array.IndexOf(args, "--safe-mode") >= 0);
                if (root.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) app.profile.FirstRun = false;
                if (smoke)
                {
                    string pictures = smokeIndex + 1 < args.Length ? args[smokeIndex + 1] : null;
                    app.Startup += delegate { app.RunSmoke(pictures); };
                }
                int benchmarkIndex = Array.IndexOf(args, "--benchmark");
                if (benchmarkIndex >= 0 && benchmarkIndex + 1 < args.Length)
                    app.Startup += delegate { app.RunBenchmark(args[benchmarkIndex + 1]); };
                if (cameraSmokeIndex >= 0 && cameraSmokeIndex + 2 < args.Length)
                    app.Startup += delegate { app.RunCameraSmoke(args[cameraSmokeIndex + 1], args[cameraSmokeIndex + 2]); };
                app.Run();
            }
        }


        Companion(string dataFolder, bool safeMode)
        {
            root = dataFolder;
            this.safeMode = safeMode;
            profile = Profile.Load(root);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            actor.Cursor = Cursors.Hand;
            speech.Foreground = Brush("#292D27");
            speech.FontSize = 13;
            bubble = new Border
            {
                Child = speech, Visibility = Visibility.Collapsed, Background = Brush("#F4EFDF"),
                CornerRadius = new CornerRadius(12), BorderBrush = Brush("#647D43"),
                BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8),
                VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false
            };
            var scene = new Grid();
            scene.Children.Add(actor);
            scene.Children.Add(bubble);
            actor.Margin = new Thickness(0, 50, 0, 0);
            overlay = new Window
            {
                Content = scene, AllowsTransparency = true, Background = Brushes.Transparent,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false
            };
            ApplySettings();
            overlay.SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(overlay).Handle;
                SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x08000000);
                HwndSource.FromHwnd(handle).AddHook(Hotkey);
                hotkey = RegisterHotKey(handle, 1, 0x4003, 0x4B);
            };
            overlay.Loaded += delegate { Place(profile.X, profile.Y); };
            overlay.MouseLeftButtonDown += BeginDrag;
            overlay.MouseMove += Drag;
            overlay.MouseLeftButtonUp += EndDrag;
            overlay.LostMouseCapture += delegate
            {
                down = null;
                if (dragging) ReleaseDrag();
            };
            var menu = new ContextMenu();
            Item(menu, "Open KeroDesk", OpenDashboard);
            Item(menu, "Say hello", Greet);
            Item(menu, "Quick tools", delegate { OpenDashboard(); Layout("Tools"); });
            Item(menu, "Enable click-through", delegate { ClickThrough(true); });
            Item(menu, "Hide Kero-chan", delegate { overlay.Hide(); });
            overlay.ContextMenu = menu;

            var trayMenu = new Forms.ContextMenuStrip();
            TrayItem(trayMenu, "Open KeroDesk", OpenDashboard);
            TrayItem(trayMenu, "Show or hide Kero-chan", Toggle);
            TrayItem(trayMenu, "Quick tools", delegate { OpenDashboard(); Layout("Tools"); });
            TrayItem(trayMenu, "Restore interaction", delegate { ClickThrough(false); overlay.Show(); });
            TrayItem(trayMenu, "Quit", delegate { Shutdown(); });
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KeroDesk.Icon.ico"))
            using (var icon = new System.Drawing.Icon(stream))
                tray = new Forms.NotifyIcon { Icon = (System.Drawing.Icon)icon.Clone(), Text = "KeroDesk", ContextMenuStrip = trayMenu, Visible = true };
            tray.DoubleClick += delegate { OpenDashboard(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
            Exit += delegate
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                if (hotkey) UnregisterHotKey(handle, 1);
                StopCamera(null, true);
                StopAmbient();
                StopChat();
                foreach (var sound in sounds.Values) sound.Dispose();
                tray.Visible = false;
                tray.Icon.Dispose();
                tray.Dispose();
            };

            frame.Tick += Tick;
            frame.Interval = TimeSpan.FromMilliseconds(66);
            frame.Start();
            Startup += delegate
            {
                overlay.Show();
                if (profile.FirstRun)
                {
                    OpenDashboard();
                    Layout("Welcome");
                }
                else if (!IsQuiet(DateTime.Now)) Say(Greeting());
            };
        }

        static SolidColorBrush Brush(string value)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        }

        static void Item(ContextMenu menu, string name, Action run)
        {
            var item = new MenuItem { Header = name };
            item.Click += delegate { run(); };
            menu.Items.Add(item);
        }

        void TrayItem(Forms.ContextMenuStrip menu, string name, Action run)
        {
            menu.Items.Add(name, null, delegate { Dispatcher.Invoke(run); });
        }

        void DisplayChanged(object sender, EventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(delegate { Place(overlay.Left, overlay.Top); }));
        }

        void ApplySettings()
        {
            overlay.Height = Math.Max(170, Math.Min(420, profile.Size));
            overlay.Width = overlay.Height * 0.72;
            overlay.Opacity = Math.Max(.3, Math.Min(1, profile.Opacity));
            overlay.Topmost = profile.Topmost;
            actor.Still = preview.Still = profile.Still || safeMode;
            actor.Outfit = preview.Outfit = ActiveOutfit();
            actor.Glasses = preview.Glasses = profile.Glasses;
        }

        void Place(double x, double y)
        {
            var work = SystemParameters.WorkArea;
            if (!double.IsNaN(x) && !double.IsNaN(y))
            {
                var source = PresentationSource.FromVisual(overlay);
                if (source != null && source.CompositionTarget != null)
                {
                    var target = source.CompositionTarget;
                    var point = target.TransformToDevice.Transform(new Point(x, y));
                    var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X, (int)point.Y));
                    var area = screen.WorkingArea;
                    var a = target.TransformFromDevice.Transform(new Point(area.Left, area.Top));
                    var b = target.TransformFromDevice.Transform(new Point(area.Right, area.Bottom));
                    work = new Rect(a, b);
                }
            }
            overlay.Left = double.IsNaN(x) ? work.Left + 12 : Math.Max(work.Left, Math.Min(x, work.Right - overlay.Width));
            overlay.Top = double.IsNaN(y) ? work.Bottom - overlay.Height - 8 :
                Math.Max(work.Top, Math.Min(y, work.Bottom - overlay.Height));
        }

        void Save()
        {
            try { profile.Save(root); }
            catch (IOException) { ReportSaveError(); }
            catch (UnauthorizedAccessException) { ReportSaveError(); }
        }

        void ReportSaveError()
        {
            tray.ShowBalloonTip(4000, "KeroDesk", "Your changes could not be saved. Check access to the local data folder.", Forms.ToolTipIcon.Warning);
        }

        void SavePosition()
        {
            Place(overlay.Left, overlay.Top);
            profile.X = overlay.Left;
            profile.Y = overlay.Top;
            Save();
        }

        void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            RememberMediaBeforeDrag();
            if (automaticScene) CancelAutomaticScene();
            down = overlay.PointToScreen(e.GetPosition(overlay));
            origin = new Point(overlay.Left, overlay.Top);
            lastDragPoint = down.Value;
            lastDragAt = clock.Elapsed.TotalSeconds;
            actor.GrabAnchor = actor.ArtPoint(e.GetPosition(actor));
            overlay.CaptureMouse();
        }

        void Drag(object sender, MouseEventArgs e)
        {
            if (!down.HasValue) return;
            Point pointer = overlay.PointToScreen(e.GetPosition(overlay));
            Vector offset = pointer - down.Value;
            if (!dragging && offset.Length < 5) return;
            double now = clock.Elapsed.TotalSeconds;
            if (!dragging)
            {
                Say("Hey! Put me somewhere with a view.");
                actor.Motion = "Picked up";
                actor.MotionStart = now;
                actor.DragLean = 0;
                overlay.Cursor = Cursors.SizeAll;
                if (!actor.Still) frame.Interval = TimeSpan.FromMilliseconds(15);
            }
            double speed = (pointer.X - lastDragPoint.X) / Math.Max(.016, now - lastDragAt);
            actor.DragLean = actor.DragLean * .45 + Math.Max(-13, Math.Min(13, speed * .012)) * .55;
            lastDragPoint = pointer;
            lastDragAt = now;
            dragging = true;
            var dpi = VisualTreeHelper.GetDpi(overlay);
            overlay.Left = origin.X + offset.X / dpi.DpiScaleX;
            overlay.Top = origin.Y + offset.Y / dpi.DpiScaleY;
        }

        void EndDrag(object sender, MouseButtonEventArgs e)
        {
            if (!down.HasValue) return;
            bool moved = dragging;
            if (!moved) PlaySound("click");
            down = null;
            if (moved) ReleaseDrag();
            overlay.ReleaseMouseCapture();
            if (moved) return;
            double time = clock.Elapsed.TotalSeconds;
            if (time - lastClick < 0.4 && lastClick > 0) OpenDashboard();
            else if (e.GetPosition(actor).Y < actor.ActualHeight * .18)
            {
                Say("Careful. Those are my extra eyes.");
                Hop();
            }
            else Greet();
            lastClick = time;
        }

        void ReleaseDrag()
        {
            dragging = false;
            overlay.ClearValue(FrameworkElement.CursorProperty);
            actor.Motion = "Settle";
            actor.MotionStart = clock.Elapsed.TotalSeconds;
            SavePosition();
            ResumeWatchingAfterDrag();
        }

        void Greet()
        {
            if (actor.Expression == "Sleepy")
            {
                actor.Expression = "Neutral";
                StartMotion("Wake");
                Say("I'm awake! I was just resting all four eyes.");
            }
            else if (clock.Elapsed.TotalSeconds - interaction < 2 && lastClick > 0)
            {
                actor.Expression = "Annoyed";
                Say("I am a frog, not a doorbell.");
            }
            else
            {
                actor.Expression = "Neutral";
                Say(Greeting());
                Hop();
            }
        }

        void Say(string line)
        {
            automaticIdleSpeech = false;
            interaction = clock.Elapsed.TotalSeconds;
            speechUntil = interaction + 5.5;
            speech.Text = line;
            bubble.Visibility = Visibility.Visible;
        }

        void Hop() { StartMotion("Hop"); PlaySound("jump"); }

        void StartMotion(string motion)
        {
            actor.WatchSustained = false;
            if (automaticScene) CancelAutomaticScene();
            if (!dragging)
            {
                actor.Motion = motion;
                actor.MotionStart = clock.Elapsed.TotalSeconds;
            }
            preview.Motion = motion;
            preview.MotionStart = clock.Elapsed.TotalSeconds;
        }

        void Toggle()
        {
            if (overlay.IsVisible) overlay.Hide();
            else { overlay.Show(); ClickThrough(false); }
        }

        void ClickThrough(bool enabled)
        {
            if (handle == IntPtr.Zero) return;
            int style = GetWindowLong(handle, -20);
            SetWindowLong(handle, -20, enabled ? style | 0x20 : style & ~0x20);
            if (enabled) tray.ShowBalloonTip(3000, "KeroDesk", "Use Restore interaction in the tray menu.", Forms.ToolTipIcon.Info);
        }

        IntPtr Hotkey(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312 && wParam.ToInt32() == 1) { Toggle(); handled = true; }
            return IntPtr.Zero;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    }
}
