using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        string watchingApp;
        double nextWatchPose;

        void ObserveMediaWindow()
        {
            if (!profile.WatchAlong || !overlay.IsVisible || actor.Still ||
                profile.FocusUntil != default(DateTime) || profile.FocusRemaining > 0 || camera != null || faceCamera != null)
            {
                StopWatching();
                return;
            }

            watchingApp = ForegroundMediaApp();
            if (watchingApp == null) { StopWatching(); return; }
            double time = clock.Elapsed.TotalSeconds;
            if (overlay.IsMouseOver || down.HasValue || dragging || actor.IsActive(time) ||
                time < nextWatchPose || (dashboard != null && dashboard.IsActive)) return;
            nextWatchPose = time + 22;
            actor.Expression = "Neutral";
            actor.Motion = "Watch along";
            actor.MotionStart = time;
        }

        void StopWatching()
        {
            watchingApp = null;
            if (actor.Motion == "Watch along")
            {
                actor.Motion = "Idle";
                actor.InvalidateVisual();
            }
        }

        static string ForegroundMediaApp()
        {
            var window = GetForegroundWindow();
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
                case "potplayer": case "potplayermini": case "potplayermini64": return "PotPlayer";
                case "chrome": case "msedge": case "firefox": case "brave": case "opera": case "opera_gx": case "vivaldi": break;
                default: return null;
            }
            var title = new StringBuilder(512);
            if (GetWindowText(window, title, title.Capacity) == 0) return null;
            return System.Text.RegularExpressions.Regex.IsMatch(title.ToString(),
                @"(?:^|\s[-–—|]\s)YouTube(?:\s*Music)?(?:$|\s[-–—|]\s)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                ? "YouTube" : null;
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int capacity);
    }
}
