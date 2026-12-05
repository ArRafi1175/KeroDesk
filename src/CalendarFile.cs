using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace KeroDesk
{
    internal static class CalendarFile
    {
        internal static void Write(TextWriter writer, IEnumerable<Chore> chores)
        {
            Line(writer, "BEGIN:VCALENDAR");
            Line(writer, "VERSION:2.0");
            Line(writer, "PRODID:-//KeroDesk//Calendar//EN");
            foreach (var chore in chores.Where(task => !task.Done && task.Due != default(DateTime)))
            {
                Line(writer, "BEGIN:VTODO");
                Line(writer, "UID:" + Guid.NewGuid().ToString("N") + "@kerodesk.local");
                Line(writer, "DTSTAMP:" + Format(DateTime.UtcNow));
                Line(writer, "DUE:" + Format(chore.Due));
                Line(writer, "SUMMARY:" + Escape(chore.Title));
                if (!string.IsNullOrEmpty(chore.Description)) Line(writer, "DESCRIPTION:" + Escape(chore.Description));
                if (!string.IsNullOrEmpty(chore.Category)) Line(writer, "CATEGORIES:" + Escape(chore.Category));
                if (chore.Recurrence == "Daily" || chore.Recurrence == "Weekly")
                    Line(writer, "RRULE:FREQ=" + chore.Recurrence.ToUpperInvariant());
                Line(writer, "END:VTODO");
            }
            Line(writer, "END:VCALENDAR");
        }

        static string Escape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\r\n", "\\n").Replace("\n", "\\n")
                .Replace("\r", "\\n").Replace(",", "\\,").Replace(";", "\\;");
        }

        static string Decode(string value)
        {
            var decoded = new StringBuilder();
            for (int index = 0; index < value.Length; index++)
            {
                char c = value[index];
                if (c == '\\' && index + 1 < value.Length)
                {
                    c = value[++index];
                    if (c == 'n' || c == 'N') c = '\n';
                }
                decoded.Append(c);
            }
            return decoded.ToString();
        }

        static string Format(DateTime utc)
        {
            return utc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        }

        static void Line(TextWriter writer, string text)
        {
            int length = 0;
            for (int index = 0; index < text.Length;)
            {
                int chars = char.IsSurrogatePair(text, index) ? 2 : 1;
                string value = text.Substring(index, chars);
                int bytes = Encoding.UTF8.GetByteCount(value);
                if (length + bytes > 75)
                {
                    writer.Write("\r\n ");
                    length = 1;
                }
                writer.Write(value);
                length += bytes;
                index += chars;
            }
            writer.Write("\r\n");
        }

        internal static List<Chore> Read(TextReader reader)
        {
            var tasks = new List<Chore>();
            Chore pending = null;
            string mode = null;
            string current = null;
            bool calendar = false;
            int depth = 0;
            Action<string> consume = delegate(string line)
            {
                int separator = line.IndexOf(':');
                if (separator < 1) return;
                string name = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                if (name == "BEGIN" && value == "VCALENDAR") { calendar = true; return; }
                if (!calendar) return;
                if (name == "BEGIN" && pending == null && (value == "VEVENT" || value == "VTODO"))
                { pending = new Chore(); mode = value; depth = 0; return; }
                if (pending == null) return;
                if (name == "BEGIN") { depth++; return; }
                if (name == "END")
                {
                    if (depth > 0) { depth--; return; }
                    if (value == mode && !string.IsNullOrWhiteSpace(pending.Title)) tasks.Add(pending);
                    pending = null;
                    return;
                }
                if (depth > 0) return;
                string[] property = name.Split(';');
                switch (property[0])
                {
                    case "SUMMARY": pending.Title = Decode(value); break;
                    case "DESCRIPTION": pending.Description = Decode(value); break;
                    case "CATEGORIES": pending.Category = Decode(value); break;
                    case "STATUS": pending.Done = value == "COMPLETED"; break;
                    case "RRULE":
                        pending.Recurrence = value == "FREQ=DAILY" ? "Daily" : value == "FREQ=WEEKLY" ? "Weekly" : "None";
                        break;
                    case "DTSTART":
                        if (mode != "VEVENT") break;
                        goto case "DUE";
                    case "DUE":
                        DateTime parsed;
                        if (DateTime.TryParseExact(value, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                            pending.Due = parsed;
                        else if (DateTime.TryParseExact(value, new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd" },
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                        {
                            var zone = TimeZoneInfo.Local;
                            if (property.Length > 1 && property[1].StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))
                            {
                                try { zone = TimeZoneInfo.FindSystemTimeZoneById(property[1].Substring(5).Trim('"')); }
                                catch (TimeZoneNotFoundException) { break; }
                                catch (InvalidTimeZoneException) { break; }
                            }
                            if (parsed.Year >= 1900 && parsed.Year <= 9990) pending.Due = Chore.ResolveWallTime(parsed, zone);
                        }
                        break;
                }
            };
            for (string line; (line = reader.ReadLine()) != null;)
            {
                if (current != null && (line.StartsWith(" ") || line.StartsWith("\t"))) current += line.Substring(1);
                else
                {
                    if (current != null) consume(current);
                    current = line;
                }
            }
            if (current != null) consume(current);
            if (!calendar) throw new InvalidDataException("This file is not an iCalendar calendar.");
            return tasks;
        }
    }

    internal sealed partial class Companion
    {
        void ExportCalendar()
        {
            var dialog = new SaveFileDialog { FileName = "KeroDesk", DefaultExt = ".ics", Filter = "iCalendar (*.ics)|*.ics" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                using (var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(false)))
                    CalendarFile.Write(writer, profile.Tasks);
                MessageBox.Show(dashboard, "Calendar exported.", "KeroDesk");
            }
            catch (IOException) { MessageBox.Show(dashboard, "The calendar could not be written.", "KeroDesk"); }
            catch (UnauthorizedAccessException) { MessageBox.Show(dashboard, "Windows denied access to that folder.", "KeroDesk"); }
        }

        void ImportCalendar()
        {
            var dialog = new OpenFileDialog { Filter = "iCalendar (*.ics)|*.ics" };
            if (dialog.ShowDialog(dashboard) != true) return;
            try
            {
                using (var file = File.OpenRead(dialog.FileName))
                {
                    if (file.Length > 2000000) throw new InvalidDataException();
                    using (var reader = new StreamReader(file))
                    {
                        var tasks = CalendarFile.Read(reader);
                        int added = 0;
                        foreach (var task in tasks.Where(task => !task.Done))
                        {
                            if (profile.Tasks.Any(item => item.Title == task.Title && item.Due == task.Due)) continue;
                            profile.Tasks.Add(task);
                            added++;
                        }
                        Save();
                        Layout("Calendar");
                        MessageBox.Show(dashboard, added + " calendar items imported.", "KeroDesk");
                    }
                }
            }
            catch (IOException) { MessageBox.Show(dashboard, "The calendar file could not be read.", "KeroDesk"); }
            catch (UnauthorizedAccessException) { MessageBox.Show(dashboard, "Windows denied access to that file.", "KeroDesk"); }
            catch (InvalidDataException) { MessageBox.Show(dashboard, "Choose a valid iCalendar file under 2 MB.", "KeroDesk"); }
        }
    }
}
