using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DailyPulseWidget
{
    public static class StreakEngine
    {
        public static DateTime ParseDate(string dateStr, DateTime fallback)
        {
            DateTime dt;
            if (!string.IsNullOrEmpty(dateStr) &&
                DateTime.TryParseExact(dateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                return dt.Date;
            }
            return fallback.Date;
        }

        public static string FormatDate(DateTime date)
        {
            return date.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Ensures state is rolled over cleanly up to currentDate, recording any completed,
        /// partial, or bunked past days, resetting daily tasks, and archiving completed one-time tasks.
        /// Returns true if a rollover occurred.
        /// </summary>
        public static bool RolloverIfNeeded(WidgetState state, DateTime currentDate)
        {
            DateTime today = currentDate.Date;
            DateTime lastActive = ParseDate(state.LastActiveDate, today);

            if (string.IsNullOrEmpty(state.FirstTrackingDate))
            {
                state.FirstTrackingDate = FormatDate(today);
            }

            if (lastActive > today)
            {
                // Clock moved backwards; keep safe without corrupting history
                state.LastActiveDate = FormatDate(today);
                SyncDaySnapshot(state, today);
                return false;
            }

            if (lastActive == today)
            {
                SyncDaySnapshot(state, today);
                return false;
            }

            // 1. Finalize lastActive date with current task states before resetting
            SyncDaySnapshot(state, lastActive);

            // Reset task streaks for daily tasks that were not completed on lastActive
            string lastActiveStr = FormatDate(lastActive);
            foreach (TaskItem t in state.Tasks)
            {
                if (t.IsDaily)
                {
                    if (!t.IsCompleted)
                    {
                        t.TaskStreak = 0;
                    }
                    t.PrevTaskStreak = t.TaskStreak;
                    t.PrevLastCompletedDate = t.LastCompletedDate;
                }
            }

            // 2. Fill any intermediate gap days (lastActive + 1 .. today - 1) as Bunked if daily tasks existed
            DateTime cursor = lastActive.AddDays(1);
            while (cursor < today)
            {
                RecordGapDay(state, cursor);
                foreach (TaskItem t in state.Tasks)
                {
                    if (t.IsDaily)
                    {
                        DateTime created = ParseDate(t.CreatedDate, lastActive);
                        if (created <= cursor)
                        {
                            t.TaskStreak = 0;
                            t.PrevTaskStreak = 0;
                        }
                    }
                }
                cursor = cursor.AddDays(1);
            }

            // 3. Refresh tasks for the new day:
            //    - Daily tasks reset to unchecked
            //    - Completed one-time tasks are cleared (already logged in lastActive history)
            //    - Uncompleted one-time tasks roll forward
            List<TaskItem> remaining = new List<TaskItem>();
            foreach (TaskItem t in state.Tasks)
            {
                if (t.IsDaily)
                {
                    t.IsCompleted = false;
                    t.PrevTaskStreak = t.TaskStreak;
                    t.PrevLastCompletedDate = t.LastCompletedDate;
                    remaining.Add(t);
                }
                else if (!t.IsCompleted)
                {
                    remaining.Add(t);
                }
            }
            state.Tasks = remaining;
            state.LastActiveDate = FormatDate(today);

            // 4. Create/update today's snapshot
            SyncDaySnapshot(state, today);
            return true;
        }

        private static void RecordGapDay(WidgetState state, DateTime gapDate)
        {
            string dateStr = FormatDate(gapDate);
            DayActivity existing = FindDay(state, dateStr);
            if (existing != null)
            {
                return;
            }

            List<string> missedDaily = new List<string>();
            foreach (TaskItem t in state.Tasks)
            {
                if (t.IsDaily)
                {
                    DateTime created = ParseDate(t.CreatedDate, gapDate);
                    if (created <= gapDate)
                    {
                        missedDaily.Add(t.Title);
                    }
                }
            }

            DayActivity act = new DayActivity();
            act.Date = dateStr;
            act.TotalDailyTasks = missedDaily.Count;
            act.CompletedDailyTasks = 0;
            act.CompletedOnceTasks = 0;
            act.MissedDailyTitles = missedDaily;
            act.Status = missedDaily.Count > 0 ? DayStatus.Bunked : DayStatus.NoDailyTasks;
            state.History.Add(act);
        }

        /// <summary>
        /// Updates the DayActivity snapshot for the given date based on current task list.
        /// </summary>
        public static void SyncDaySnapshot(WidgetState state, DateTime date)
        {
            string dateStr = FormatDate(date);
            DayActivity act = FindDay(state, dateStr);
            if (act == null)
            {
                act = new DayActivity();
                act.Date = dateStr;
                state.History.Add(act);
            }

            int totalDaily = 0;
            int doneDaily = 0;
            int doneOnce = 0;
            List<string> completedTitles = new List<string>();
            List<string> missedDailyTitles = new List<string>();

            foreach (TaskItem t in state.Tasks)
            {
                if (t.IsDaily)
                {
                    totalDaily++;
                    if (t.IsCompleted)
                    {
                        doneDaily++;
                        completedTitles.Add(t.Title);
                    }
                    else
                    {
                        missedDailyTitles.Add(t.Title);
                    }
                }
                else if (t.IsCompleted)
                {
                    doneOnce++;
                    completedTitles.Add(t.Title + " (Once)");
                }
            }

            act.TotalDailyTasks = totalDaily;
            act.CompletedDailyTasks = doneDaily;
            act.CompletedOnceTasks = doneOnce;
            act.CompletedTaskTitles = completedTitles;
            act.MissedDailyTitles = missedDailyTitles;

            if (totalDaily == 0)
            {
                act.Status = doneOnce > 0 ? DayStatus.Completed : DayStatus.NoDailyTasks;
            }
            else if (doneDaily >= totalDaily)
            {
                act.Status = DayStatus.Completed;
            }
            else if (doneDaily > 0)
            {
                act.Status = DayStatus.Partial;
            }
            else
            {
                act.Status = DayStatus.Bunked;
            }
        }

        public static void ToggleTaskCompletion(WidgetState state, TaskItem task, bool isCompleted, DateTime currentDate)
        {
            DateTime today = currentDate.Date;
            string todayStr = FormatDate(today);
            string yesterdayStr = FormatDate(today.AddDays(-1));

            task.IsCompleted = isCompleted;

            if (task.IsDaily)
            {
                if (isCompleted)
                {
                    if (task.LastCompletedDate != todayStr)
                    {
                        task.PrevLastCompletedDate = task.LastCompletedDate;
                        task.PrevTaskStreak = task.TaskStreak;
                        task.LastCompletedDate = todayStr;
                        if (task.PrevLastCompletedDate == yesterdayStr)
                        {
                            task.TaskStreak = task.PrevTaskStreak + 1;
                        }
                        else
                        {
                            task.TaskStreak = 1;
                        }
                        if (task.TaskStreak > task.BestTaskStreak)
                        {
                            task.BestTaskStreak = task.TaskStreak;
                        }
                    }
                }
                else
                {
                    if (task.LastCompletedDate == todayStr)
                    {
                        task.TaskStreak = task.PrevTaskStreak;
                        task.LastCompletedDate = task.PrevLastCompletedDate;
                    }
                }
            }
            else
            {
                if (isCompleted)
                {
                    task.LastCompletedDate = todayStr;
                }
                else if (task.LastCompletedDate == todayStr)
                {
                    task.LastCompletedDate = "";
                }
            }

            SyncDaySnapshot(state, today);
        }

        public static DayActivity FindDay(WidgetState state, string dateStr)
        {
            for (int i = 0; i < state.History.Count; i++)
            {
                if (state.History[i].Date == dateStr)
                {
                    return state.History[i];
                }
            }
            return null;
        }

        public static StreakStats ComputeStats(WidgetState state, DateTime currentDate)
        {
            DateTime today = currentDate.Date;
            string todayStr = FormatDate(today);
            DateTime firstDate = ParseDate(state.FirstTrackingDate, today);

            // Build lookup by date string
            Dictionary<string, DayActivity> byDate = new Dictionary<string, DayActivity>();
            foreach (DayActivity act in state.History)
            {
                if (!string.IsNullOrEmpty(act.Date))
                {
                    byDate[act.Date] = act;
                    DateTime d = ParseDate(act.Date, firstDate);
                    if (d < firstDate)
                    {
                        firstDate = d;
                    }
                }
            }

            StreakStats stats = new StreakStats();
            stats.FirstDate = firstDate;
            stats.ContinuingDaysSpan = Math.Max(1, (today - firstDate).Days + 1);

            // Compute Current Streak:
            // If today is Completed, start from today; otherwise start from yesterday
            DayActivity todayAct;
            bool todayCompleted = byDate.TryGetValue(todayStr, out todayAct) && todayAct.Status == DayStatus.Completed;
            DateTime streakCursor = todayCompleted ? today : today.AddDays(-1);
            int currentStreak = 0;
            while (streakCursor >= firstDate)
            {
                DayActivity act;
                if (byDate.TryGetValue(FormatDate(streakCursor), out act) && act.Status == DayStatus.Completed)
                {
                    currentStreak++;
                    streakCursor = streakCursor.AddDays(-1);
                }
                else
                {
                    break;
                }
            }
            stats.CurrentStreak = currentStreak;

            // Scan all days from firstDate to today for BestStreak, ActiveCompletedDays, PartialDays, and BunkedDays
            int bestStreak = 0;
            int runningStreak = 0;
            int trackableDays = 0;

            DateTime scan = firstDate;
            while (scan <= today)
            {
                string key = FormatDate(scan);
                DayActivity act;
                if (byDate.TryGetValue(key, out act))
                {
                    if (act.Status == DayStatus.Completed)
                    {
                        runningStreak++;
                        if (runningStreak > bestStreak)
                        {
                            bestStreak = runningStreak;
                        }
                        stats.ActiveCompletedDays++;
                        trackableDays++;
                    }
                    else if (act.Status == DayStatus.Partial)
                    {
                        runningStreak = 0;
                        stats.PartialDays++;
                        trackableDays++;
                    }
                    else if (act.Status == DayStatus.Bunked)
                    {
                        runningStreak = 0;
                        // Only count past days as bunked (today isn't over yet)
                        if (scan < today)
                        {
                            stats.BunkedDaysCount++;
                            stats.BunkedDays.Add(act);
                            trackableDays++;
                        }
                    }
                    else
                    {
                        // NoDailyTasks
                        runningStreak = 0;
                    }
                }
                else
                {
                    runningStreak = 0;
                }

                scan = scan.AddDays(1);
            }

            stats.BestStreak = Math.Max(bestStreak, currentStreak);
            stats.BunkedDays.Reverse(); // newest bunked days first
            stats.ConsistencyPercent = trackableDays > 0
                ? Math.Round((double)stats.ActiveCompletedDays / trackableDays * 100.0, 0)
                : (todayCompleted ? 100.0 : 0.0);

            return stats;
        }
    }
}
