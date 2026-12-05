using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        static readonly byte[] CalendarEntropy = Encoding.UTF8.GetBytes("KeroDesk.GoogleCalendar.iCal");
        CancellationTokenSource calendarSync;
        string CalendarTokenFile { get { return Path.Combine(root, "calendar-feed.dat"); } }

        static Uri GoogleFeed(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                !string.Equals(uri.Host, "calendar.google.com", StringComparison.OrdinalIgnoreCase) ||
                !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo) ||
                !uri.AbsolutePath.StartsWith("/calendar/ical/", StringComparison.Ordinal) ||
                !uri.AbsolutePath.EndsWith(".ics", StringComparison.OrdinalIgnoreCase))
                return null;
            return uri;
        }

        void ForgetStoredCalendar()
        {
            if (calendarSync != null) calendarSync.Cancel();
            if (File.Exists(CalendarTokenFile)) File.Delete(CalendarTokenFile);
        }

        void GoogleCalendarControls(Action redraw)
        {
            if (safeMode) return;
            Copy("Google Calendar · read-only", 20);
            Copy("Paste the iCal address from Google Calendar’s Integrate calendar settings. Refresh to pull events into this view.");
            var address = new PasswordBox { MaxLength = 4096, Padding = new Thickness(7), Margin = new Thickness(0, 0, 0, 8) };
            System.Windows.Automation.AutomationProperties.SetName(address, "Google Calendar iCal address");
            page.Children.Add(address);
            var status = Copy(File.Exists(CalendarTokenFile) ? "Calendar connected." : "No calendar connected.");
            var actions = new WrapPanel();
            var refresh = ButtonFor("Refresh Google events", delegate { });
            var forget = ButtonFor("Disconnect", delegate
            {
                try
                {
                    ForgetStoredCalendar();
                    profile.CalendarEvents.Clear();
                    address.Clear();
                    Save();
                    redraw();
                    status.Text = "Calendar disconnected.";
                }
                catch (IOException) { status.Text = "The saved connection could not be removed."; }
                catch (UnauthorizedAccessException) { status.Text = "The saved connection could not be removed."; }
            });
            refresh.Click += async delegate
            {
                if (calendarSync != null) return;
                bool newAddress = !string.IsNullOrWhiteSpace(address.Password);
                var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                calendarSync = cancellation;
                refresh.IsEnabled = false;
                try
                {
                    string raw;
                    if (newAddress) raw = address.Password;
                    else if (File.Exists(CalendarTokenFile))
                        raw = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(CalendarTokenFile), CalendarEntropy, DataProtectionScope.CurrentUser));
                    else { status.Text = "Enter your Google Calendar iCal address."; return; }
                    var uri = GoogleFeed(raw);
                    if (uri == null) { status.Text = "Enter an HTTPS iCal address from Google Calendar."; return; }
                    status.Text = "Reading calendar…";
                    List<Chore> events;
                    using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
                    {
                        client.MaxResponseContentBufferSize = 8000000;
                        using (var response = await client.GetAsync(uri, cancellation.Token))
                        {
                            response.EnsureSuccessStatusCode();
                            var contents = await response.Content.ReadAsStringAsync();
                            using (var input = new StringReader(contents)) events = CalendarFile.Read(input);
                        }
                    }
                    if (cancellation.IsCancellationRequested) return;
                    if (newAddress)
                    {
                        Directory.CreateDirectory(root);
                        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(uri.AbsoluteUri), CalendarEntropy, DataProtectionScope.CurrentUser);
                        File.WriteAllBytes(CalendarTokenFile, encrypted);
                        address.Clear();
                    }
                    profile.CalendarEvents = events.Where(item => item != null && !item.Done).ToList();
                    Save();
                    redraw();
                    status.Text = profile.CalendarEvents.Count + " Google events refreshed.";
                }
                catch (HttpRequestException) { status.Text = "Google Calendar did not return the feed. Check the address and connection."; }
                catch (TaskCanceledException) { status.Text = "Calendar refresh stopped."; }
                catch (CryptographicException) { status.Text = "This Windows account could not open the saved calendar address."; }
                catch (IOException) { status.Text = "The calendar feed or local connection could not be read."; }
                catch (UnauthorizedAccessException) { status.Text = "Windows denied access to the saved connection."; }
                finally { calendarSync = null; cancellation.Dispose(); refresh.IsEnabled = true; }
            };
            actions.Children.Add(refresh);
            actions.Children.Add(forget);
            page.Children.Add(actions);
        }
    }
}
