using System;
using System.IO;

namespace KeroDesk
{
    internal static class Checks
    {
        public static int Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "KeroDesk-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var now = DateTime.UtcNow;
                foreach (Move opponent in Enum.GetValues(typeof(Move)))
                foreach (Move player in Enum.GetValues(typeof(Move)))
                {
                    var round = new Round(opponent, now);
                    bool blocked = false;
                    try { round.Finish(player, now.AddSeconds(-1)); }
                    catch (InvalidOperationException) { blocked = true; }
                    if (!blocked) return 1;
                    bool win = player == Move.Rock && opponent == Move.Scissors ||
                        player == Move.Paper && opponent == Move.Rock || player == Move.Scissors && opponent == Move.Paper;
                    if (round.Finish(player, now) != (player == opponent ? 0 : win ? 1 : -1)) return 2;
                    blocked = false;
                    try { round.Finish(player, now); }
                    catch (InvalidOperationException) { blocked = true; }
                    if (!blocked) return 3;
                }
                var profile = new Profile { Name = "Kero", FocusUntil = now };
                profile.Tasks.Add(new Chore { Title = "Read", Due = now, Reminded = true });
                profile.Save(root);
                profile.Name = "Changed";
                profile.Save(root);
                var restored = Profile.Load(root);
                if (restored.Name != "Changed" || restored.FocusUntil != now ||
                    restored.Tasks[0].Title != "Read" || restored.Tasks[0].Due != now ||
                    !restored.Tasks[0].Reminded) return 4;
                File.WriteAllText(Path.Combine(root, "profile.xml"), "invalid XML");
                if (Profile.Load(root).Name != "Kero") return 5;
                var recurring = new Chore { Title = "Repeat", Due = now.AddDays(-16), Recurrence = "Weekly",
                    Subtasks = "[x] Finished" };
                var next = recurring.Complete(now);
                if (next == null || next.Due <= now || next.Due > now.AddDays(8) || next.Subtasks != "[ ] Finished") return 6;
                var newYork = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
                DateTime gap = Chore.ResolveWallTime(new DateTime(2026, 3, 8, 2, 30, 0), newYork);
                if (gap != new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc)) return 7;
                DateTime overlap = Chore.ResolveWallTime(new DateTime(2026, 11, 1, 1, 30, 0), newYork);
                if (overlap != new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc)) return 8;
                using (var writer = new StringWriter())
                {
                    next.Description = "Study, stretch; and breathe" + Environment.NewLine + "One page";
                    CalendarFile.Write(writer, new[] { next });
                    using (var reader = new StringReader(writer.ToString()))
                    {
                        var tasks = CalendarFile.Read(reader);
                        if (tasks.Count != 1 || tasks[0].Title != next.Title || tasks[0].Recurrence != "Weekly" ||
                            !tasks[0].Description.StartsWith("Study, stretch; and breathe")) return 9;
                    }
                }
                var board = new[] { 1, 1, 0, 0, 2, 0, 0, 0, 0 };
                if (Companion.TicBest(board, new[] { 2, 3, 5, 6, 7, 8 }) != 2 || board[2] != 0) return 10;
                decimal answer;
                if (!Companion.Calculate("(2 + 3) * 4", out answer) || answer != 20 ||
                    Companion.Calculate("1 / 0", out answer)) return 11;
                return 0;
            }
            finally
            {
                string path = Path.Combine(root, "profile.xml");
                foreach (string file in new[] { path, path + ".tmp", path + ".bak" })
                    if (File.Exists(file)) File.Delete(file);
                if (Directory.Exists(root)) Directory.Delete(root);
            }
        }
    }
}
