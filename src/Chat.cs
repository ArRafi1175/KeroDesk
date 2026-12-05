using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        static readonly Uri Ollama = new Uri("http://127.0.0.1:11434/");
        CancellationTokenSource chatCancellation;
        SpeechRecognitionEngine microphone;
        SpeechSynthesizer voice;
        DispatcherTimer micWindow;

        static HttpClient LocalClient(int timeout)
        {
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
            {
                BaseAddress = Ollama, Timeout = TimeSpan.FromSeconds(timeout), MaxResponseContentBufferSize = 262144
            };
        }

        sealed class ModelEnvelope { public ModelRow[] models { get; set; } }
        sealed class ModelRow { public string name { get; set; } }
        sealed class ChatEnvelope { public ChatLine message { get; set; } }
        sealed class ChatLine { public string content { get; set; } }

        void Chat()
        {
            Heading("Chat with Kero-chan");
            var prompt = Input("Message");
            prompt.MaxLength = 1200; prompt.AcceptsReturn = true; prompt.MinHeight = 55;
            var reply = Copy("Kero-chan is listening when you send a message.", 19);
            Button confirm = ButtonFor("Save proposed reminder", delegate { });
            confirm.Visibility = Visibility.Collapsed;
            confirm.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(confirm);
            Chore pending = null;
            confirm.Click += delegate
            {
                if (pending == null || pending.Due <= DateTime.UtcNow) return;
                profile.Tasks.Add(pending);
                pending = null;
                Save();
                confirm.Visibility = Visibility.Collapsed;
                reply.Text = "Reminder saved.";
            };
            ActionButton("Send", delegate
            {
                string text = prompt.Text.Trim();
                if (text.Length == 0) return;
                if (chatCancellation != null) chatCancellation.Cancel();
                pending = null;
                confirm.Visibility = Visibility.Collapsed;
                Chore task;
                if (TryReminder(text, DateTime.Now, out task))
                {
                    pending = task;
                    reply.Text = "Proposed reminder  ·  " + task.Title + "  ·  " + task.Due.ToLocalTime().ToString("f");
                    confirm.Visibility = Visibility.Visible;
                }
                else if (text.StartsWith("remind", StringComparison.OrdinalIgnoreCase))
                    reply.Text = "Try “remind me tomorrow at 3 PM to finish my coursework”.";
                else if (text.IndexOf("focus", StringComparison.OrdinalIgnoreCase) >= 0)
                    reply.Text = "Pick one thing to work on for a short focus session. I'll sit with you.";
                else if (text.IndexOf("task", StringComparison.OrdinalIgnoreCase) >= 0)
                    reply.Text = "You have " + profile.Tasks.Count(item => !item.Done) + " open tasks.";
                else
                    reply.Text = Greeting();
            });
            if (!profile.VoiceDisabled && !safeMode) BuildVoice(prompt, reply);
            else Copy("Voice features are disabled in Settings.");

            if (safeMode) { Copy("Ollama is disabled in safe mode."); return; }
            Copy("Optional local Ollama connection", 20);
            Copy("Only the message you send is passed to Ollama on this PC. Choose a local model.");
            var memory = Input("What Kero-chan should remember", profile.AiMemory ?? "");
            memory.MaxLength = 1200;
            memory.AcceptsReturn = true;
            memory.MinHeight = 50;
            ActionButton("Save memory on this PC", delegate
            {
                profile.AiMemory = memory.Text.Trim();
                Save();
            });
            var useMemory = new CheckBox { Content = "Include saved memory in the next request", Foreground = InkColor };
            var useTasks = new CheckBox { Content = "Include up to 20 open tasks in the next request", Foreground = InkColor };
            page.Children.Add(useMemory);
            page.Children.Add(useTasks);
            var models = new ComboBox { MinWidth = 170, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetName(models, "Ollama model");
            page.Children.Add(models);
            var status = Copy("");
            var send = ButtonFor("Send to local model", delegate { });
            send.IsEnabled = false;
            send.HorizontalAlignment = HorizontalAlignment.Left;
            ActionButton("Find installed Ollama models", async delegate
            {
                if (chatCancellation != null) chatCancellation.Cancel();
                var cancel = new CancellationTokenSource();
                chatCancellation = cancel;
                status.Text = "Looking for local models…";
                try
                {
                    using (var client = LocalClient(4))
                    using (var response = await client.GetAsync("api/tags", cancel.Token))
                    {
                        response.EnsureSuccessStatusCode();
                        var result = new JavaScriptSerializer().Deserialize<ModelEnvelope>(await response.Content.ReadAsStringAsync());
                        if (cancel.IsCancellationRequested) return;
                        var names = (result.models ?? new ModelRow[0]).Where(model => model != null &&
                            !string.IsNullOrWhiteSpace(model.name) && model.name.Length <= 160 &&
                            model.name.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) < 0).Select(model => model.name).ToArray();
                        models.ItemsSource = names;
                        models.SelectedIndex = names.Length > 0 ? 0 : -1;
                        send.IsEnabled = names.Length > 0;
                        status.Text = names.Length > 0 ? "Local models found." : "No local Ollama models found.";
                    }
                }
                catch (HttpRequestException) { if (!cancel.IsCancellationRequested) status.Text = "Ollama is unavailable on this PC."; }
                catch (TaskCanceledException) { if (!cancel.IsCancellationRequested) status.Text = "Ollama did not respond."; }
                catch (InvalidOperationException) { status.Text = "Ollama returned an unreadable response."; }
                catch (ArgumentException) { status.Text = "Ollama returned an unreadable response."; }
                finally { if (chatCancellation == cancel) chatCancellation = null; cancel.Dispose(); }
            });
            send.Click += async delegate
            {
                string model = models.SelectedItem as string;
                string text = prompt.Text.Trim();
                if (string.IsNullOrEmpty(model) || text.Length == 0 || chatCancellation != null) return;
                var cancel = new CancellationTokenSource();
                chatCancellation = cancel;
                send.IsEnabled = false;
                confirm.Visibility = Visibility.Collapsed;
                status.Text = "Waiting for the local model…";
                try
                {
                    string localContext = "";
                    if (useMemory.IsChecked == true && !string.IsNullOrWhiteSpace(profile.AiMemory))
                        localContext += "\nUser-approved memory:\n" + profile.AiMemory.Substring(0, Math.Min(1200, profile.AiMemory.Length));
                    if (useTasks.IsChecked == true)
                        localContext += "\nUser-approved task titles:\n" + string.Join("\n", profile.Tasks.Where(task => !task.Done)
                            .Take(20).Select(task => task.Title.Substring(0, Math.Min(120, task.Title.Length)) +
                                (task.Due == default(DateTime) ? "" : " · due " + task.Due.ToLocalTime().ToString("g"))));
                    useMemory.IsChecked = false;
                    useTasks.IsChecked = false;
                    var body = new JavaScriptSerializer().Serialize(new
                    {
                        model, stream = false, keep_alive = 0,
                        options = new { num_predict = 240 },
                        messages = new[] {
                            new { role = "system", content = "You are Kero-chan, a friendly desktop companion. Keep replies brief. You cannot take actions, inspect files, or set reminders." },
                            new { role = "user", content = text + localContext }
                        }
                    });
                    using (var client = LocalClient(45))
                    using (var input = new StringContent(body, Encoding.UTF8, "application/json"))
                    using (var response = await client.PostAsync("api/chat", input, cancel.Token))
                    {
                        response.EnsureSuccessStatusCode();
                        var result = new JavaScriptSerializer().Deserialize<ChatEnvelope>(await response.Content.ReadAsStringAsync());
                        if (cancel.IsCancellationRequested) return;
                        string message = result != null && result.message != null ? result.message.content : null;
                        reply.Text = string.IsNullOrWhiteSpace(message) ? "The model returned no reply." : message.Substring(0, Math.Min(2400, message.Length));
                        status.Text = "";
                    }
                }
                catch (HttpRequestException) { if (!cancel.IsCancellationRequested) status.Text = "The model request failed."; }
                catch (TaskCanceledException) { if (!cancel.IsCancellationRequested) status.Text = "The model did not respond in time."; }
                catch (InvalidOperationException) { status.Text = "The model returned an unreadable response."; }
                catch (ArgumentException) { status.Text = "The model returned an unreadable response."; }
                finally { if (chatCancellation == cancel) chatCancellation = null; cancel.Dispose(); send.IsEnabled = true; }
            };
            page.Children.Add(send);
        }

        internal static bool TryReminder(string input, DateTime now, out Chore chore)
        {
            chore = null;
            var relative = Regex.Match(input, @"^remind me in\s+(\d{1,4})\s+(minutes?|hours?|days?)\s+to\s+(.{1,250})$", RegexOptions.IgnoreCase);
            int count;
            if (relative.Success && int.TryParse(relative.Groups[1].Value, out count) && count > 0)
            {
                string unit = relative.Groups[2].Value.ToLowerInvariant();
                TimeSpan after = unit.StartsWith("day") ? TimeSpan.FromDays(count) : unit.StartsWith("hour") ?
                    TimeSpan.FromHours(count) : TimeSpan.FromMinutes(count);
                if (after.TotalDays <= 366 && !string.IsNullOrWhiteSpace(relative.Groups[3].Value))
                {
                    chore = new Chore { Title = relative.Groups[3].Value.Trim(), Due = now.ToUniversalTime().Add(after) };
                    return true;
                }
            }
            var match = Regex.Match(input, @"^remind me (today|tomorrow|next (?:Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday)) at\s+(.{1,16}?)\s+to\s+(.{1,250})$", RegexOptions.IgnoreCase);
            DateTime time;
            if (!match.Success || !(DateTime.TryParseExact(match.Groups[2].Value.ToUpperInvariant(),
                new[] { "h tt", "htt", "h:mm tt", "h:mmtt", "H:mm" }, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out time))) return false;
            DateTime local = now.Date.Add(time.TimeOfDay);
            if (string.Equals(match.Groups[1].Value, "tomorrow", StringComparison.OrdinalIgnoreCase)) local = local.AddDays(1);
            if (match.Groups[1].Value.StartsWith("next ", StringComparison.OrdinalIgnoreCase))
            {
                DayOfWeek weekday;
                if (!Enum.TryParse(match.Groups[1].Value.Substring(5), true, out weekday)) return false;
                int days = (7 + (int)weekday - (int)now.DayOfWeek) % 7;
                local = local.AddDays(days == 0 ? 7 : days);
            }
            if (local <= now) return false;
            chore = new Chore { Title = match.Groups[3].Value.Trim(), Due = Chore.ResolveWallTime(local, TimeZoneInfo.Local) };
            return !string.IsNullOrWhiteSpace(chore.Title);
        }

        void BuildVoice(TextBox prompt, TextBlock reply)
        {
            Copy("Windows voice", 20);
            var status = Copy("");
            string[] names;
            try
            {
                if (voice == null) voice = new SpeechSynthesizer();
                names = voice.GetInstalledVoices().Where(item => item.Enabled).Select(item => item.VoiceInfo.Name).ToArray();
            }
            catch (InvalidOperationException) { names = new string[0]; }
            catch (System.Runtime.InteropServices.COMException) { names = new string[0]; }
            catch (NullReferenceException) { names = new string[0]; }
            if (names.Length == 0 && voice != null) { voice.Dispose(); voice = null; }
            if (names.Length > 0)
            {
                var voices = Choices("Voice", profile.Voice, names);
                voices.SelectionChanged += delegate { profile.Voice = (string)voices.SelectedItem; Save(); };
                SliderSetting("Voice volume", 0, 100, profile.Volume, delegate(double value) { profile.Volume = (int)value; });
                ToggleSetting("Mute voice and sounds", profile.Mute, delegate(bool value)
                { profile.Mute = value; if (value) { StopAmbient(); if (voice != null) voice.SpeakAsyncCancelAll(); } });
                ActionButton("Read reply aloud", delegate
                {
                    if (profile.Mute || voice == null) { status.Text = "Voice is muted."; return; }
                    try
                    {
                        voice.SpeakAsyncCancelAll();
                        voice.SelectVoice((string)voices.SelectedItem);
                        voice.Volume = Math.Max(0, Math.Min(100, profile.Volume));
                        voice.SpeakAsync(reply.Text);
                        StartMotion("Talk");
                    }
                    catch (InvalidOperationException) { status.Text = "Windows could not play this voice."; }
                    catch (System.Runtime.InteropServices.COMException) { status.Text = "Windows could not play this voice."; }
                });
            }
            ActionButton("Dictate one message", delegate
            {
                if (microphone != null) { StopMicrophone(); status.Text = "Microphone off."; return; }
                try
                {
                    var engine = new SpeechRecognitionEngine();
                    microphone = engine;
                    engine.LoadGrammar(new DictationGrammar());
                    engine.SetInputToDefaultAudioDevice();
                    engine.InitialSilenceTimeout = TimeSpan.FromSeconds(5);
                    engine.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs args)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (microphone != engine) return;
                            if (args.Result != null) prompt.Text = args.Result.Text;
                            status.Text = args.Result == null ? "Microphone off. No speech recognised." : "Microphone off. Review your message before sending.";
                            StopMicrophone();
                        }));
                    };
                    status.Text = "Microphone on • listening for one message";
                    micWindow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
                    micWindow.Tick += delegate { StopMicrophone(); status.Text = "Microphone off."; };
                    micWindow.Start();
                    engine.RecognizeAsync(RecognizeMode.Single);
                }
                catch (InvalidOperationException) { StopMicrophone(); status.Text = "Windows dictation or the microphone is unavailable."; }
                catch (System.Runtime.InteropServices.COMException) { StopMicrophone(); status.Text = "Windows could not open the microphone."; }
                catch (PlatformNotSupportedException) { StopMicrophone(); status.Text = "Windows dictation is unavailable."; }
                catch (NullReferenceException) { StopMicrophone(); status.Text = "Windows dictation has no default audio device."; }
            });
        }

        void StopChat()
        {
            if (chatCancellation != null) chatCancellation.Cancel();
            chatCancellation = null;
            if (voice != null)
            {
                voice.SpeakAsyncCancelAll();
                voice.Dispose();
                voice = null;
            }
            StopMicrophone();
        }

        void StopMicrophone()
        {
            if (micWindow != null) { micWindow.Stop(); micWindow = null; }
            var engine = microphone;
            microphone = null;
            if (engine == null) return;
            try { engine.RecognizeAsyncCancel(); }
            catch (InvalidOperationException) { }
            engine.Dispose();
        }
    }
}
