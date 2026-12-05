using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace KeroDesk
{
    public sealed class Profile
    {
        public string Name = "";
        public double Size = 260;
        public double Opacity = 1;
        public bool Still;
        public bool IdleScenes = true;
        public bool IdleRoasts = true;
        public bool WatchAlong = true;
        public bool IdleMusicAudio;
        public string AiMemory = "";
        public List<Chore> CalendarEvents = new List<Chore>();
        public bool Dark;
        public bool FollowWindowsTheme = true;
        public bool Topmost = true;
        public double X = double.NaN;
        public double Y = double.NaN;
        public List<Chore> Tasks = new List<Chore>();
        public int FocusSessions;
        public int FocusMinutes;
        public int DailyFocusGoal = 50;
        public int FocusLength = 25;
        public int ShortBreak = 5;
        public int LongBreak = 15;
        public string FocusKind = "Focus";
        public int FocusPlanned;
        public List<FocusRecord> FocusHistory = new List<FocusRecord>();
        public List<GameRecord> GameHistory = new List<GameRecord>();
        public int WinStreak;
        public int BestStreak;
        public int Experience;
        public string Personality = "Funny";
        public bool FirstRun = true;
        public string Notes = "";
        public bool Quiet;
        public double WaterReminderMinutes;
        public DateTime WaterReminderAt;
        public string Outfit = "Moss";
        public bool Glasses;
        public bool SeasonalLooks = true;
        public string Birthday = "";
        public bool CameraDisabled;
        public bool VoiceDisabled;
        public bool SystemAwareness;
        public bool HideFullscreen;
        public bool QuietHours;
        public int QuietStart = 22;
        public int QuietEnd = 8;
        public int DialogueMinutes = 10;
        public int Volume = 65;
        public bool Mute;
        public bool Ambient;
        public bool InactivityPausesFocus;
        public string Voice = "";
        public string Goal = "";
        public List<Shortcut> Shortcuts = new List<Shortcut>();
        public List<WellnessReminder> Wellness = new List<WellnessReminder>();
        public int Wins;
        public int Losses;
        public int Draws;
        public DateTime FocusUntil;
        public double FocusRemaining;

        static readonly XmlSerializer Serializer = new XmlSerializer(typeof(Profile));
        static string FilePath(string root) { return Path.Combine(root, "profile.xml"); }

        public static Profile Load(string root)
        {
            string path = FilePath(root);
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    using (var stream = File.OpenRead(candidate))
                        return (Profile)Serializer.Deserialize(stream);
                }
                catch (InvalidOperationException) { }
                catch (IOException) { }
            }
            return new Profile();
        }

        public static Profile Import(Stream stream)
        {
            var settings = new System.Xml.XmlReaderSettings
            { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4000000 };
            using (var reader = System.Xml.XmlReader.Create(stream, settings))
            {
                var value = (Profile)Serializer.Deserialize(reader);
                if (value == null || value.Tasks == null || value.FocusHistory == null || value.GameHistory == null ||
                    value.Shortcuts == null || value.Wellness == null || double.IsInfinity(value.Size) ||
                    double.IsNaN(value.Size) || double.IsInfinity(value.Opacity) || double.IsNaN(value.Opacity) ||
                    value.Tasks.Exists(task => task == null || string.IsNullOrWhiteSpace(task.Title)) ||
                    value.Shortcuts.Exists(shortcut => shortcut == null) ||
                    value.Wellness.Exists(item => item == null))
                    throw new InvalidDataException("Invalid profile.");
                value.CameraDisabled = true;
                value.VoiceDisabled = true;
                value.FirstRun = false;
                return value;
            }
        }

        public void Save(string root)
        {
            Directory.CreateDirectory(root);
            string path = FilePath(root);
            using (var stream = File.Create(path + ".tmp"))
            {
                Serializer.Serialize(stream, this);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
            else File.Move(path + ".tmp", path);
        }
    }

    public sealed class WellnessReminder
    {
        public string Kind;
        public int Minutes;
        public DateTime Due;
    }

    public sealed class Shortcut
    {
        public string Name;
        public string Target;
        public bool IsWebsite;
        public override string ToString() { return Name; }
    }

    public sealed class FocusRecord
    {
        public DateTime Ended;
        public int Minutes;
        public string Kind;
    }

    public sealed class GameRecord
    {
        public DateTime Played;
        public string Game;
        public string Result;
        public string Details;
    }

    public sealed class Chore
    {
        public string Title;
        public DateTime Due;
        public bool Done;
        public bool Reminded;
        public string Description = "";
        public string Category = "";
        public string Priority = "Normal";
        public string Recurrence = "None";
        public string Subtasks = "";
        public DateTime Completed;
        public DateTime SnoozeUntil;

        public DateTime ReminderTime { get { return SnoozeUntil > Due ? SnoozeUntil : Due; } }

        public Chore Complete(DateTime now)
        {
            Done = true;
            Completed = now;
            return NextOccurrence(now);
        }

        Chore NextOccurrence(DateTime now)
        {
            if (Due == default(DateTime) || (Recurrence != "Daily" && Recurrence != "Weekly")) return null;
            int step = Recurrence == "Daily" ? 1 : 7;
            TimeZoneInfo zone = TimeZoneInfo.Local;
            DateTime wallTime = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(Due, zone), DateTimeKind.Unspecified);
            DateTime today = TimeZoneInfo.ConvertTimeFromUtc(now, zone);
            int elapsedDays = Math.Max(0, (today.Date - wallTime.Date).Days);
            wallTime = wallTime.AddDays(step * Math.Max(1, elapsedDays / step));
            DateTime due = ResolveWallTime(wallTime, zone);
            if (due <= now) due = ResolveWallTime(wallTime.AddDays(step), zone);
            return new Chore { Title = Title, Description = Description, Due = due, Category = Category,
                Priority = Priority, Recurrence = Recurrence, Subtasks = ResetSubtasks(Subtasks) };
        }

        internal static DateTime ResolveWallTime(DateTime input, TimeZoneInfo zone)
        {
            DateTime wall = DateTime.SpecifyKind(input, DateTimeKind.Unspecified);
            while (zone.IsInvalidTime(wall)) wall = wall.AddMinutes(1);
            if (zone.IsAmbiguousTime(wall))
            {
                TimeSpan[] offsets = zone.GetAmbiguousTimeOffsets(wall);
                return new DateTimeOffset(wall, offsets[0] > offsets[1] ? offsets[0] : offsets[1]).UtcDateTime;
            }
            return TimeZoneInfo.ConvertTimeToUtc(wall, zone);
        }

        static string ResetSubtasks(string value)
        {
            return System.Text.RegularExpressions.Regex.Replace(value ?? "", @"(?m)^\[x\]", "[ ]");
        }
        public override string ToString()
        {
            return (Done ? "Done  ·  " : Priority == "High" ? "High priority  ·  " : "") + Title + (Due == default(DateTime) ? "" : "  ·  " + Due.ToLocalTime().ToString("g"));
        }
    }

    internal enum Move { Rock, Paper, Scissors }

    internal sealed class Round
    {
        public readonly Move Opponent;
        public readonly DateTime RevealAt;
        bool finished;

        public Round(Move opponent, DateTime revealAt)
        {
            Opponent = opponent;
            RevealAt = revealAt;
        }

        public int Finish(Move player, DateTime now)
        {
            if (finished || now < RevealAt) throw new InvalidOperationException("The round is closed.");
            finished = true;
            return ((3 + (int)player - (int)Opponent) % 3 + 1) % 3 - 1;
        }
    }
}
