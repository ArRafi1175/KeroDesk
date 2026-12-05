using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace KeroDesk
{
    internal sealed class Camera : IDisposable
    {
        public const string Package = "KeroDesk.Camera.zip";
        readonly string directory = Path.Combine(Path.GetTempPath(), "kd-" + Guid.NewGuid().ToString("N").Substring(0, 16));
        readonly object gate = new object();
        readonly string arguments;
        readonly bool testing;
        Process process;
        Task lifetime;
        bool disposed;
        string frame;
        public event Action<string> Message;

        public Camera(int device, int samples, double confidence, string fixture = null, bool blink = false)
        {
            arguments = string.Format(CultureInfo.InvariantCulture, "--device {0} --frames {1} --confidence {2:F2}",
                device, samples, confidence);
            if (blink) arguments += " --blink";
            testing = fixture != null;
            if (fixture != null) arguments += " --fixture-stream \"" + Path.GetFullPath(fixture) + "\"";
        }

        public void Start() { lifetime = Task.Run((Action)Run); }

        void Run()
        {
            try
            {
                using (var archive = Assembly.GetExecutingAssembly().GetManifestResourceStream(Package))
                {
                    if (archive == null) throw new InvalidOperationException();
                    Directory.CreateDirectory(directory);
                    using (var zip = new ZipArchive(archive, ZipArchiveMode.Read))
                    foreach (var entry in zip.Entries)
                    {
                        lock (gate) if (disposed) return;
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string destination = Path.GetFullPath(Path.Combine(directory, entry.FullName));
                        if (!destination.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException();
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        entry.ExtractToFile(destination);
                    }
                }
                var info = new ProcessStartInfo
                {
                    FileName = Path.Combine(directory, "python.exe"), WorkingDirectory = directory,
                    Arguments = "-I -B worker.py " + arguments, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                info.EnvironmentVariables.Remove("SD_ENABLE_ASIO");
                info.EnvironmentVariables.Remove("MATPLOTLIBRC");
                info.EnvironmentVariables["MPLBACKEND"] = "Agg";
                info.EnvironmentVariables["MPLCONFIGDIR"] = directory;
                using (var child = new Process { StartInfo = info })
                {
                    child.ErrorDataReceived += delegate { };
                    lock (gate)
                    {
                        if (disposed) return;
                        if (!child.Start()) throw new InvalidOperationException();
                        process = child;
                    }
                    try
                    {
                        child.BeginErrorReadLine();
                        for (string line; (line = child.StandardOutput.ReadLine()) != null;)
                        {
                            if (line.StartsWith("FRAME ", StringComparison.Ordinal))
                            {
                                if (line.Length < 150000) Interlocked.Exchange(ref frame, line.Substring(6));
                            }
                            else Publish(line);
                        }
                        child.WaitForExit();
                    }
                    finally { lock (gate) { process = null; } }
                }
            }
            catch (IOException error) { Publish("ERROR The camera package could not be opened." + (testing ? " " + error : "")); }
            catch (UnauthorizedAccessException) { Publish("ERROR Windows denied access to the camera worker."); }
            catch (System.ComponentModel.Win32Exception) { Publish("ERROR The camera worker could not start."); }
            catch (InvalidOperationException) { Publish("ERROR This build could not start the camera worker."); }
            finally
            {
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Publish("CLOSED ");
            }
        }

        public void Arm(int token) { Send("ARM " + token.ToString(CultureInfo.InvariantCulture)); }

        void Send(string command)
        {
            lock (gate)
            {
                if (disposed || process == null || process.HasExited) return;
                try { process.StandardInput.WriteLine(command); }
                catch (IOException) { }
                catch (InvalidOperationException) { }
            }
        }

        void Publish(string line)
        {
            var callback = Message;
            if (callback != null) callback(line);
        }

        public BitmapSource TakePreview()
        {
            string jpeg = Interlocked.Exchange(ref frame, null);
            if (jpeg == null) return null;
            try
            {
                using (var stream = new MemoryStream(Convert.FromBase64String(jpeg)))
                    return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            catch (FormatException) { return null; }
        }

        public void Dispose() { Stop(false); }

        public void Stop(bool wait)
        {
            lock (gate)
            {
                if (!disposed)
                {
                    Send("STOP");
                    disposed = true;
                }
            }
            if (wait)
            {
                if (lifetime != null && !lifetime.Wait(450))
                {
                    Kill();
                    lifetime.Wait(950);
                }
            }
            else Task.Delay(1200).ContinueWith(delegate { Kill(); });
        }

        void Kill()
        {
            lock (gate)
            {
                try { if (process != null && !process.HasExited) process.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
    }
}
