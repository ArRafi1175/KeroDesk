using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        string watchingApp;
        string lastMediaApp;
        IntPtr lastMediaWindow;
        double lastMediaTime = double.NegativeInfinity;
        double nextMediaPoll;
        double resumeWatchingAt = double.PositiveInfinity;
        bool watchFromDesktop;

        bool CanWatch()
        {
            return !safeMode && profile.WatchAlong && overlay.IsVisible && !actor.Still &&
                !fullscreenHidOverlay && profile.FocusUntil == default(DateTime) && profile.FocusRemaining <= 0 &&
                camera == null && faceCamera == null;
        }

        void RememberMediaBeforeDrag()
        {
            if (!CanWatch()) return;
            IntPtr foreground = GetForegroundWindow();
            string media = MediaApp(foreground);
            if (media != null) RememberMedia(foreground, media, clock.Elapsed.TotalSeconds);
        }

        void ResumeWatchingAfterDrag()
        {
            double now = clock.Elapsed.TotalSeconds;
            resumeWatchingAt = now + .72;
            watchFromDesktop = lastMediaWindow != IntPtr.Zero && now - lastMediaTime <= 15;
            nextMediaPoll = now;
        }

        void RememberMedia(IntPtr window, string app, double now)
        {
            lastMediaWindow = window;
            lastMediaApp = app;
            lastMediaTime = now;
        }

        void ObserveMediaWindow(double now)
        {
            if (now < nextMediaPoll) return;
            nextMediaPoll = now + .60;
            if (!CanWatch())
            {
                StopWatching();
                watchFromDesktop = false;
                resumeWatchingAt = double.PositiveInfinity;
                return;
            }

            IntPtr foreground = GetForegroundWindow();
            string media = MediaApp(foreground);
            if (media != null) RememberMedia(foreground, media, now);
            else if (watchFromDesktop && (foreground == handle || IsDesktopShell(foreground)) &&
                     IsWindowVisible(lastMediaWindow) && !IsIconic(lastMediaWindow) &&
                     MediaApp(lastMediaWindow) == lastMediaApp)
            {
                media = lastMediaApp;
            }
            else if (foreground != handle && !IsDesktopShell(foreground))
            {
                watchFromDesktop = false;
                resumeWatchingAt = double.PositiveInfinity;
            }

            if (media == null)
            {
                StopWatching();
                return;
            }

            watchingApp = media;
            if (down.HasValue || dragging) return;
            if (actor.Motion == "Watch along" && actor.WatchSustained) return;
            bool resume = now >= resumeWatchingAt;
            if (actor.IsActive(now) && !automaticScene && !resume) return;
            if (now < resumeWatchingAt && !double.IsPositiveInfinity(resumeWatchingAt)) return;
            if (automaticScene) CancelAutomaticScene();
            resumeWatchingAt = double.PositiveInfinity;
            actor.Expression = "Neutral";
            actor.WatchFacingRight = WatchFacesRight(lastMediaWindow);
            actor.WatchSustained = true;
            actor.Motion = "Watch along";
            actor.MotionStart = now;
            actor.InvalidateVisual();
        }

        bool WatchFacesRight(IntPtr window)
        {
            NativeRect rect;
            if (!overlay.IsLoaded || !GetWindowRect(window, out rect)) return true;
            var location = overlay.PointToScreen(new Point(overlay.ActualWidth / 2, overlay.ActualHeight / 2));
            return ((double)rect.Left + rect.Right) / 2 >= location.X;
        }

        void StopWatching()
        {
            watchingApp = null;
            if (!actor.WatchSustained) return;
            actor.WatchSustained = false;
            if (actor.Motion == "Watch along")
            {
                double now = clock.Elapsed.TotalSeconds;
                actor.WatchReturnAge = Math.Min(.78, Math.Max(0, now - actor.MotionStart));
                actor.Motion = actor.WatchReturnAge > .34 && overlay.IsVisible && !actor.Still && !dragging
                    ? "Turn back" : "Idle";
                actor.MotionStart = now;
                actor.InvalidateVisual();
            }
        }

        static bool IsDesktopShell(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            var name = new StringBuilder(64);
            if (GetClassName(window, name, name.Capacity) == 0) return false;
            var value = name.ToString();
            return value == "Progman" || value == "WorkerW" || value == "Shell_TrayWnd" || value == "Shell_SecondaryTrayWnd";
        }

        static string MediaApp(IntPtr window)
        {
            if (window == IntPtr.Zero) return null;
            uint processId;
            GetWindowThreadProcessId(window, out processId);
            if (processId == 0 || processId > int.MaxValue) return null;
            string processName;
            try
            {
                using (var process = Process.GetProcessById((int)processId)) processName = process.ProcessName;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }

            switch (processName.ToLowerInvariant())
            {
                case "potplayer": case "potplayer64": case "potplayermini": case "potplayermini64": return "PotPlayer";
                case "chrome": case "msedge": case "firefox": case "brave": case "opera": case "opera_gx":
                case "vivaldi": case "youtube": break;
                default: return null;
            }
            var title = new StringBuilder(512);
            if (GetWindowText(window, title, title.Capacity) == 0) return null;
            return System.Text.RegularExpressions.Regex.IsMatch(title.ToString(),
                @"(?:^|\s[-–—|]\s)YouTube(?:\s*Music)?(?:$|\s[-–—|]\s)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                ? "YouTube" : null;
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder text, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int capacity);
    }
}
