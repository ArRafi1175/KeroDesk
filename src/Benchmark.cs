using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        void RunBenchmark(string path)
        {
            overlay.ContentRendered += delegate
            {
                double firstFrame = clock.Elapsed.TotalMilliseconds;
                var warmup = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                warmup.Tick += delegate
                {
                    warmup.Stop();
                    var wall = Stopwatch.StartNew();
                    var process = Process.GetCurrentProcess();
                    var cpuAtStart = process.TotalProcessorTime;
                    var idle = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                    idle.Tick += delegate
                    {
                        idle.Stop();
                        process.Refresh();
                        double sampleTime = wall.Elapsed.TotalSeconds;
                        double cpu = (process.TotalProcessorTime - cpuAtStart).TotalSeconds / sampleTime * 100;
                        double memory = process.WorkingSet64 / 1048576.0;
                        process.Dispose();
                        StartMotion("Dance");
                        long firstCount = actor.RenderCount;
                        wall.Restart();
                        var active = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };
                        active.Tick += delegate
                        {
                            active.Stop();
                            double callbacks = (actor.RenderCount - firstCount) / wall.Elapsed.TotalSeconds;
                            try
                            {
                                File.WriteAllLines(path, new[]
                                {
                                    string.Format(CultureInfo.InvariantCulture, "Construction to first WPF render: {0:F1} ms", firstFrame),
                                    string.Format(CultureInfo.InvariantCulture, "Idle CPU, one logical core scale: {0:F2}%", cpu),
                                    string.Format(CultureInfo.InvariantCulture, "Idle working set: {0:F1} MiB", memory),
                                    string.Format(CultureInfo.InvariantCulture, "Idle sample duration: {0:F2} seconds", sampleTime),
                                    string.Format(CultureInfo.InvariantCulture, "Dance animation WPF render callbacks: {0:F1}/s", callbacks),
                                    "OS: " + Environment.OSVersion
                                });
                                Shutdown(0);
                            }
                            catch (IOException) { Shutdown(1); }
                            catch (UnauthorizedAccessException) { Shutdown(1); }
                        };
                        active.Start();
                    };
                    idle.Start();
                };
                warmup.Start();
            };
        }
    }
}
