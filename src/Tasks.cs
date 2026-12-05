using System.Collections.Generic;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        string taskFilter = "Open";
        string taskSearch = "";
        DateTime calendarDate = DateTime.Today;

        void Tasks()
        {
            Heading("Tasks");
            var filter = Choices("View", taskFilter, "Open", "Today", "This week", "Overdue", "Completed", "All");
            var search = Input("Search tasks", taskSearch);
            var list = new ListBox { MinHeight = 76, MaxHeight = 160, Margin = new Thickness(0, 0, 0, 10) };
            AutomationProperties.SetName(list, "Saved tasks");
            page.Children.Add(list);
            var status = Copy("");
            Action refresh = delegate
            {
                taskFilter = filter.SelectedItem as string ?? "Open";
                taskSearch = search.Text;
                DateTime today = DateTime.Today;
                DateTime week = today.AddDays(7);
                DateTime now = DateTime.UtcNow;
                var tasks = profile.Tasks.Where(task =>
                    (taskFilter == "All" || (taskFilter == "Completed" ? task.Done :
                    !task.Done && (taskFilter == "Open" || (task.Due != default(DateTime) &&
                    (taskFilter == "Today" ? task.Due.ToLocalTime().Date == today :
                    taskFilter == "This week" ? task.Due.ToLocalTime().Date >= today && task.Due.ToLocalTime().Date < week :
                    task.Due < now))))) &&
                    (string.IsNullOrWhiteSpace(taskSearch) || string.Join(" ", task.Title, task.Category, task.Description)
                        .IndexOf(taskSearch.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0));
                list.ItemsSource = tasks.OrderBy(task => task.Done).ThenBy(task =>
                    task.Due == default(DateTime) ? DateTime.MaxValue : task.Due).ToArray();
                status.Text = list.Items.Count == 0 ? "No tasks match this view." : "";
            };
            filter.SelectionChanged += delegate { refresh(); };
            search.TextChanged += delegate { refresh(); };
            var title = Input("Task");
            var due = Input("Due date and time, optional (" + DateTime.Now.ToString("g") + ")");
            var details = Input("Description, optional");
            details.AcceptsReturn = true;
            details.MinHeight = 45;
            var category = Input("Category, optional");
            var priority = Choices("Priority", "Normal", "Low", "Normal", "High");
            var recurrence = Choices("Repeat", "None", "None", "Daily", "Weekly");
            var subtasks = Input("Subtasks, one per line. Use [x] to mark a step complete.");
            subtasks.AcceptsReturn = true;
            subtasks.MinHeight = 44;
            Action clear = delegate
            {
                list.SelectedItem = null;
                title.Clear(); due.Clear(); details.Clear(); category.Clear(); subtasks.Clear();
                priority.SelectedItem = "Normal"; recurrence.SelectedItem = "None";
            };
            list.SelectionChanged += delegate
            {
                var task = list.SelectedItem as Chore;
                if (task == null) { clear(); return; }
                title.Text = task.Title;
                due.Text = task.Due == default(DateTime) ? "" : task.Due.ToLocalTime().ToString("g");
                details.Text = task.Description ?? "";
                category.Text = task.Category ?? "";
                priority.SelectedItem = task.Priority;
                recurrence.SelectedItem = task.Recurrence;
                subtasks.Text = task.Subtasks ?? "";
            };
            var actions = new WrapPanel();
            actions.Children.Add(ButtonFor("Save task", delegate
            {
                DateTime parsed = default(DateTime);
                if (string.IsNullOrWhiteSpace(title.Text)) { status.Text = "Enter a task name."; return; }
                if (!string.IsNullOrWhiteSpace(due.Text) && !DateTime.TryParse(due.Text, CultureInfo.CurrentCulture,
                        DateTimeStyles.AllowWhiteSpaces, out parsed))
                { status.Text = "Enter a date and time in the format shown above."; return; }
                if (parsed == default(DateTime) && (string)recurrence.SelectedItem != "None")
                { status.Text = "A recurring task needs a due date."; return; }
                if (parsed != default(DateTime) && (parsed.Year < 1900 || parsed.Year > 9990))
                { status.Text = "Choose a date between 1900 and 9990."; return; }
                var selected = list.SelectedItem as Chore;
                var task = selected ?? new Chore();
                task.Title = title.Text.Trim();
                task.Description = details.Text.Trim();
                task.Category = category.Text.Trim();
                task.Priority = (string)priority.SelectedItem;
                task.Recurrence = (string)recurrence.SelectedItem;
                task.Subtasks = subtasks.Text.Trim();
                DateTime newDue = parsed == default(DateTime) ? parsed : Chore.ResolveWallTime(parsed, TimeZoneInfo.Local);
                if (task.Due != newDue) { task.Reminded = false; task.SnoozeUntil = default(DateTime); }
                task.Due = newDue;
                if (selected == null) profile.Tasks.Add(task);
                Save();
                refresh();
                list.SelectedItem = task;
                status.Text = "Task saved.";
            }));
            actions.Children.Add(ButtonFor("New task", delegate { clear(); title.Focus(); }));
            actions.Children.Add(ButtonFor("Complete or reopen", delegate
            {
                var task = list.SelectedItem as Chore;
                if (task == null) { status.Text = "Select a task first."; return; }
                if (task.Done)
                {
                    task.Done = false;
                    task.Completed = default(DateTime);
                }
                else
                {
                    var next = task.Complete(DateTime.UtcNow);
                    if (next != null && !profile.Tasks.Any(item => !item.Done && item.Title == next.Title &&
                        item.Category == next.Category && item.Due == next.Due)) profile.Tasks.Add(next);
                    profile.Experience += 10;
                    Say("You finished it! I'm proud of you.");
                    StartMotion("Celebrate");
                }
                Save(); refresh();
            }));
            actions.Children.Add(ButtonFor("Snooze 10 min", delegate
            {
                var task = list.SelectedItem as Chore;
                if (task == null || task.Done || task.Due == default(DateTime))
                { status.Text = "Select an open task with a due date."; return; }
                var now = DateTime.UtcNow;
                task.SnoozeUntil = (task.Due > now ? task.Due : now).AddMinutes(10);
                task.Reminded = false;
                Save();
                status.Text = "Reminder set for " + task.SnoozeUntil.ToLocalTime().ToString("g") + ".";
            }));
            actions.Children.Add(ButtonFor("Delete selected", delegate
            {
                var task = list.SelectedItem as Chore;
                if (task == null) { status.Text = "Select a task first."; return; }
                if (MessageBox.Show(dashboard, "Delete this task?", "KeroDesk", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                profile.Tasks.Remove(task);
                Save(); refresh(); clear();
            }));
            page.Children.Add(actions);
            refresh();
        }

        ComboBox Choices(string label, string selected, params string[] values)
        {
            Copy(label);
            var control = new ComboBox { ItemsSource = values, SelectedItem = selected,
                HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 142, Margin = new Thickness(0, 0, 0, 9) };
            if (control.SelectedIndex < 0) control.SelectedIndex = 0;
            AutomationProperties.SetName(control, label);
            page.Children.Add(control);
            return control;
        }

        void Calendar()
        {
            Heading("Calendar");
            var dates = new System.Windows.Controls.Calendar { SelectedDate = calendarDate, DisplayDate = calendarDate,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
            AutomationProperties.SetName(dates, "Task due dates");
            page.Children.Add(dates);
            var dayTitle = Copy("", 19);
            var list = new ListBox { MaxHeight = 220 };
            AutomationProperties.SetName(list, "Tasks due on the selected date");
            page.Children.Add(list);
            Action update = delegate
            {
                if (!dates.SelectedDate.HasValue) return;
                calendarDate = dates.SelectedDate.Value;
                dayTitle.Text = calendarDate.ToString("D");
                var tasks = profile.Tasks.Where(task => task.Due != default(DateTime) && task.Due.ToLocalTime().Date == calendarDate)
                    .OrderBy(task => task.Due).ToArray();
                var events = (profile.CalendarEvents ?? new List<Chore>()).Where(item => item.Due != default(DateTime) &&
                    item.Due.ToLocalTime().Date == calendarDate).OrderBy(item => item.Due)
                    .Select(item => item.Due.ToLocalTime().ToString("t") + " · " + item.Title + " · Google Calendar");
                var entries = tasks.Select(task => task.ToString()).Concat(events).ToArray();
                list.ItemsSource = entries.Length == 0 ? new[] { "No tasks or events due." } : entries;
            };
            dates.SelectedDatesChanged += delegate { update(); };
            update();
            ActionButton("Export calendar", ExportCalendar);
            ActionButton("Import calendar", ImportCalendar);
            GoogleCalendarControls(update);
        }
    }
}
