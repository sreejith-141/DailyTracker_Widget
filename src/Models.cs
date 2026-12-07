using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace DailyPulseWidget
{
    [DataContract]
    public class TaskItem
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Title { get; set; }

        [DataMember]
        public bool IsDaily { get; set; }

        [DataMember]
        public bool IsCompleted { get; set; }

        [DataMember]
        public string CreatedDate { get; set; } // yyyy-MM-dd

        [DataMember]
        public string LastCompletedDate { get; set; } // yyyy-MM-dd

        [DataMember]
        public int TaskStreak { get; set; }

        [DataMember]
        public int BestTaskStreak { get; set; }

        [DataMember]
        public int PrevTaskStreak { get; set; }

        [DataMember]
        public string PrevLastCompletedDate { get; set; }

        public TaskItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            IsDaily = true;
            IsCompleted = false;
            CreatedDate = DateTime.Today.ToString("yyyy-MM-dd");
            LastCompletedDate = "";
            TaskStreak = 0;
            BestTaskStreak = 0;
            PrevTaskStreak = 0;
            PrevLastCompletedDate = "";
        }
    }

    public enum DayStatus
    {
        NoDailyTasks = 0,
        Bunked = 1,
        Partial = 2,
        Completed = 3
    }

    [DataContract]
    public class DayActivity
    {
        [DataMember]
        public string Date { get; set; } // yyyy-MM-dd

        [DataMember]
        public int TotalDailyTasks { get; set; }

        [DataMember]
        public int CompletedDailyTasks { get; set; }

        [DataMember]
        public int CompletedOnceTasks { get; set; }

        [DataMember]
        public List<string> CompletedTaskTitles { get; set; }

        [DataMember]
        public List<string> MissedDailyTitles { get; set; }

        [DataMember]
        public int StatusCode { get; set; } // maps to DayStatus

        public DayActivity()
        {
            Date = "";
            CompletedTaskTitles = new List<string>();
            MissedDailyTitles = new List<string>();
        }

        public DayStatus Status
        {
            get { return (DayStatus)StatusCode; }
            set { StatusCode = (int)value; }
        }
    }

    [DataContract]
    public class WidgetSettings
    {
        [DataMember]
        public double WindowLeft { get; set; }

        [DataMember]
        public double WindowTop { get; set; }

        [DataMember]
        public bool HasSavedPosition { get; set; }

        [DataMember]
        public bool AlwaysOnTop { get; set; }

        [DataMember]
        public bool StartWithWindows { get; set; }

        [DataMember]
        public double Opacity { get; set; }

        public WidgetSettings()
        {
            WindowLeft = -1;
            WindowTop = -1;
            HasSavedPosition = false;
            AlwaysOnTop = true;
            StartWithWindows = false;
            Opacity = 0.96;
        }
    }

    [DataContract]
    public class WidgetState
    {
        [DataMember]
        public string FirstTrackingDate { get; set; } // yyyy-MM-dd

        [DataMember]
        public string LastActiveDate { get; set; } // yyyy-MM-dd

        [DataMember]
        public List<TaskItem> Tasks { get; set; }

        [DataMember]
        public List<DayActivity> History { get; set; }

        [DataMember]
        public WidgetSettings Settings { get; set; }

        public WidgetState()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            FirstTrackingDate = today;
            LastActiveDate = today;
            Tasks = new List<TaskItem>();
            History = new List<DayActivity>();
            Settings = new WidgetSettings();
        }
    }

    public class StreakStats
    {
        public int CurrentStreak { get; set; }
        public int BestStreak { get; set; }
        public int ContinuingDaysSpan { get; set; }
        public int ActiveCompletedDays { get; set; }
        public int PartialDays { get; set; }
        public int BunkedDaysCount { get; set; }
        public double ConsistencyPercent { get; set; }
        public DateTime FirstDate { get; set; }
        public List<DayActivity> BunkedDays { get; set; }

        public StreakStats()
        {
            BunkedDays = new List<DayActivity>();
        }
    }
}
