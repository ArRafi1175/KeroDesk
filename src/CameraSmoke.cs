using System;
using System.IO;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        void RunCameraSmoke(string fixture, string report)
        {
            smokeCameraFixture = fixture;
            OpenDashboard();
            Layout("Play");
            Press("Turn on camera");
            var timeout = DateTime.UtcNow.AddSeconds(25);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            bool started = false, previewed = false;
            timer.Tick += delegate
            {
                try
                {
                    if (camera == null) throw new InvalidOperationException(cameraStatus);
                    if (cameraPreview != null && cameraPreview.Source != null) previewed = true;
                    if (cameraReady && !started)
                    {
                        Press("Start round");
                        started = true;
                        Require(!cameraArmed, "camera waits for countdown");
                    }
                    if (DateTime.UtcNow > timeout) throw new TimeoutException("No verified gesture arrived.");
                    if (!started || round != null) return;
                    Require(previewed, "camera preview decoded");
                    Require(gameResult.StartsWith("You played Scissors.", StringComparison.Ordinal), "correct fresh gesture");
                    Require(profile.Wins + profile.Losses + profile.Draws == 1, "one accepted result");
                    var worker = camera;
                    worker.Message += delegate(string message)
                    {
                        if (message != "CLOSED " || Dispatcher.HasShutdownStarted) return;
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            File.WriteAllText(report, "Packaged camera path passed with a prerecorded Scissors fixture. " +
                                "Preview decoded, countdown gated the move, one round scored, worker closed.");
                            Shutdown(0);
                        }));
                    };
                    timer.Stop();
                    Press("Turn off camera");
                    Require(camera == null, "camera closed in UI");
                    var stop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
                    stop.Tick += delegate
                    {
                        stop.Stop();
                        File.WriteAllText(report, "Camera worker did not exit.");
                        Shutdown(1);
                    };
                    stop.Start();
                }
                catch (Exception error)
                {
                    timer.Stop();
                    File.WriteAllText(report, error.ToString());
                    Shutdown(1);
                }
            };
            timer.Start();
        }
    }
}
