using System;
using System.IO;
using System.Runtime.Serialization.Json;
using DailyPulseWidget;

namespace DailyPulseWidgetTests
{
    public static class StreakTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void AssertEqual(object expected, object actual, string name)
        {
            if (!Equals(expected, actual))
            {
                Console.WriteLine("FAIL [" + name + "]: expected <" + expected + "> but got <" + actual + ">");
                _failed++;
            }
            else
            {
                Console.WriteLine("PASS [" + name + "]");
                _passed++;
            }
        }

        private static void AssertTrue(bool cond, string name)
        {
            AssertEqual(true, cond, name);
        }

        public static int Main()
        {
            DateTime day1 = new DateTime(2026, 12, 1);
            DateTime day2 = new DateTime(2026, 12, 2);
            DateTime day3 = new DateTime(2026, 12, 3);
            DateTime day6 = new DateTime(2026, 12, 6);

            // 1. Setup Day 1 with 2 daily tasks and 2 one-time tasks
            WidgetState state = new WidgetState();
            state.FirstTrackingDate = StreakEngine.FormatDate(day1);
            state.LastActiveDate = StreakEngine.FormatDate(day1);

            TaskItem d1 = new TaskItem { Title = "Workout", IsDaily = true, CreatedDate = StreakEngine.FormatDate(day1) };
            TaskItem d2 = new TaskItem { Title = "Read 20m", IsDaily = true, CreatedDate = StreakEngine.FormatDate(day1) };
            TaskItem o1 = new TaskItem { Title = "Pay bill", IsDaily = false, CreatedDate = StreakEngine.FormatDate(day1) };
            TaskItem o2 = new TaskItem { Title = "Clean desk", IsDaily = false, CreatedDate = StreakEngine.FormatDate(day1) };
            state.Tasks.Add(d1);
            state.Tasks.Add(d2);
            state.Tasks.Add(o1);
            state.Tasks.Add(o2);

            // Complete both daily tasks and one-time o1; toggle d1 off and back on to test idempotency
            StreakEngine.ToggleTaskCompletion(state, d1, true, day1);
            StreakEngine.ToggleTaskCompletion(state, d1, false, day1);
            AssertEqual(0, d1.TaskStreak, "Toggle off restores streak to 0");
            StreakEngine.ToggleTaskCompletion(state, d1, true, day1);
            AssertEqual(1, d1.TaskStreak, "Toggle back on sets streak to 1");

            StreakEngine.ToggleTaskCompletion(state, d2, true, day1);
            StreakEngine.ToggleTaskCompletion(state, o1, true, day1);

            StreakStats statsDay1 = StreakEngine.ComputeStats(state, day1);
            AssertEqual(1, statsDay1.CurrentStreak, "Day 1 completed -> streak 1");
            AssertEqual(1, statsDay1.ContinuingDaysSpan, "Day 1 span -> 1");
            AssertEqual(0, statsDay1.BunkedDaysCount, "Day 1 bunked -> 0");

            // 2. Rollover to Day 2: daily tasks reset, completed o1 removed, uncompleted o2 kept
            bool rolled = StreakEngine.RolloverIfNeeded(state, day2);
            AssertTrue(rolled, "Rollover Day1 -> Day2 occurred");
            AssertEqual(3, state.Tasks.Count, "Completed one-time task removed, 3 tasks remain");
            AssertTrue(!d1.IsCompleted && !d2.IsCompleted, "Daily tasks refreshed to unchecked");
            AssertTrue(!o2.IsCompleted, "Uncompleted one-time task carried forward");

            // Before completing Day 2, streak from Day 1 should still show as 1
            StreakStats statsDay2Morning = StreakEngine.ComputeStats(state, day2);
            AssertEqual(1, statsDay2Morning.CurrentStreak, "Day 2 morning preserves yesterday streak 1");

            // Complete both daily tasks on Day 2
            StreakEngine.ToggleTaskCompletion(state, d1, true, day2);
            StreakEngine.ToggleTaskCompletion(state, d2, true, day2);
            AssertEqual(2, d1.TaskStreak, "d1 task streak increments to 2");

            StreakStats statsDay2Done = StreakEngine.ComputeStats(state, day2);
            AssertEqual(2, statsDay2Done.CurrentStreak, "Day 2 completed -> streak 2");
            AssertEqual(2, statsDay2Done.BestStreak, "Best streak -> 2");

            // 3. Rollover to Day 3 and only complete 1 of 2 daily tasks (Partial)
            StreakEngine.RolloverIfNeeded(state, day3);
            StreakEngine.ToggleTaskCompletion(state, d1, true, day3);
            // Leave d2 unchecked on Day 3

            // 4. Skip Day 4 and Day 5 completely, open app on Day 6!
            StreakEngine.RolloverIfNeeded(state, day6);

            StreakStats statsDay6 = StreakEngine.ComputeStats(state, day6);
            AssertEqual(0, statsDay6.CurrentStreak, "Current streak reset to 0 after missed days");
            AssertEqual(2, statsDay6.BestStreak, "Best streak preserved as 2");
            AssertEqual(6, statsDay6.ContinuingDaysSpan, "Continuing span Dec 1..Dec 6 -> 6 days");
            AssertEqual(2, statsDay6.ActiveCompletedDays, "Completed days -> 2 (Dec 1, Dec 2)");
            AssertEqual(1, statsDay6.PartialDays, "Partial days -> 1 (Dec 3)");
            AssertEqual(2, statsDay6.BunkedDaysCount, "Bunked days -> 2 (Dec 4, Dec 5)");
            AssertEqual("2026-12-05", statsDay6.BunkedDays[0].Date, "Most recent bunked day is Dec 5");
            AssertEqual("2026-12-04", statsDay6.BunkedDays[1].Date, "Older bunked day is Dec 4");
            AssertEqual(0, d1.TaskStreak, "d1 streak reset after bunked days");

            // 5. JSON round-trip test
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(WidgetState));
            byte[] json;
            using (MemoryStream ms = new MemoryStream())
            {
                ser.WriteObject(ms, state);
                json = ms.ToArray();
            }
            WidgetState roundTrip;
            using (MemoryStream ms2 = new MemoryStream(json))
            {
                roundTrip = (WidgetState)ser.ReadObject(ms2);
            }
            AssertEqual(state.Tasks.Count, roundTrip.Tasks.Count, "JSON round-trip task count");
            AssertEqual(state.History.Count, roundTrip.History.Count, "JSON round-trip history count");

            Console.WriteLine("Summary: " + _passed + " passed, " + _failed + " failed.");
            return _failed == 0 ? 0 : 1;
        }
    }
}
