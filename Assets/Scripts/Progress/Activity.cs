using System;
using System.Collections.Generic;
using System.Linq;

namespace Aib.Progress
{
    /// <summary>What the learner did on one calendar day; exists as soon as the app was opened that day.</summary>
    [Serializable]
    public class DayActivity
    {
        public string date;   // yyyy-MM-dd
        public float seconds; // time in the app, without idle minutes
        public int lessons;   // lesson parts finished
        public int reviews;   // reviews, practices and recalls finished
        public int texts;     // reading texts finished
        public int letters;   // letters learned (their day was finished)
        public int words;     // words learned
    }

    /// <summary>How a day looks in the calendar, from least to most.</summary>
    public enum DayMark { None, Opened, Review, Lesson }

    /// <summary>The history behind the profile screen: time spent, the calendar, streaks and weekly totals.</summary>
    public static class ActivityLog
    {
        /// <summary>The daily portion shown as the goal: small on purpose.</summary>
        public const int GoalMinutes = 10;

        public static DayActivity Find(this ProgressData p, DateTime day)
        {
            var key = DayUnlock.Format(day);
            // Today is almost always the last one.
            for (int i = p.days.Count - 1; i >= 0; i--)
                if (p.days[i].date == key) return p.days[i];
            return null;
        }

        public static DayActivity Today(this ProgressData p, DateTime now)
        {
            var day = p.Find(now);
            if (day == null) p.days.Add(day = new DayActivity { date = DayUnlock.Format(now) });
            return day;
        }

        public static DayMark Mark(DayActivity day) =>
            day == null ? DayMark.None
            : day.lessons > 0 ? DayMark.Lesson
            : day.reviews + day.texts > 0 ? DayMark.Review
            : DayMark.Opened;

        /// <summary>
        /// Days in a row with something finished (a lesson, a review or a text). Today not being done yet
        /// doesn't break the row: there is still time.
        /// </summary>
        public static int Streak(ProgressData p, DateTime now)
        {
            var day = now.Date;
            if (Mark(p.Find(day)) < DayMark.Review) day = day.AddDays(-1);
            int n = 0;
            while (Mark(p.Find(day)) >= DayMark.Review) { n++; day = day.AddDays(-1); }
            return n;
        }

        /// <summary>Totals of the last <paramref name="count"/> days, today included.</summary>
        public static DayActivity Sum(ProgressData p, DateTime now, int count)
        {
            var from = now.Date.AddDays(1 - count);
            return Sum(p.days.Where(d => DayUnlock.Parse(d.date) >= from && DayUnlock.Parse(d.date) <= now.Date));
        }

        public static DayActivity Sum(IEnumerable<DayActivity> days)
        {
            var sum = new DayActivity();
            foreach (var d in days)
            {
                sum.seconds += d.seconds;
                sum.lessons += d.lessons;
                sum.reviews += d.reviews;
                sum.texts += d.texts;
                sum.letters += d.letters;
                sum.words += d.words;
            }
            return sum;
        }

        /// <summary>Average minutes on the days when time was counted; 0 when there are none.</summary>
        public static int AverageMinutes(ProgressData p)
        {
            var timed = p.days.Where(d => d.seconds >= 60).ToList();
            return timed.Count == 0 ? 0 : Minutes(timed.Average(d => d.seconds));
        }

        public static int Minutes(float seconds) => (int)Math.Round(seconds / 60, MidpointRounding.AwayFromZero);

        /// <summary>"1 ч 20 мин", "7 мин", "меньше минуты".</summary>
        public static string Duration(float seconds)
        {
            int m = Minutes(seconds);
            if (m == 0) return "меньше минуты";
            return m < 60 ? $"{m} мин" : m % 60 == 0 ? $"{m / 60} ч" : $"{m / 60} ч {m % 60} мин";
        }

        /// <summary>Russian plural: 1 день, 2 дня, 5 дней.</summary>
        public static string Plural(int n, string one, string few, string many)
        {
            int tens = n % 100, units = n % 10;
            return $"{n} " + (tens >= 11 && tens <= 14 ? many : units == 1 ? one : units >= 2 && units <= 4 ? few : many);
        }

        /// <summary>More days than this finished on one date were opened with «Открыть все уроки», not learned.</summary>
        const int UnlockedAtOnce = 10;

        /// <summary>
        /// Progress made before the history existed: lesson days are known from the results (their time is not),
        /// so the calendar doesn't start empty. Runs once, while the history is still empty.
        /// </summary>
        public static void Backfill(ProgressData p, Func<int, (int letters, int words)> learnedOn)
        {
            if (p.days.Count > 0) return;
            foreach (var group in p.results.GroupBy(r => r.date).Where(g => g.Count() <= UnlockedAtOnce).OrderBy(g => g.Key))
            {
                var day = new DayActivity { date = group.Key, lessons = group.Count() };
                foreach (var r in group)
                {
                    var (letters, words) = learnedOn(r.day);
                    day.letters += letters;
                    day.words += words;
                }
                p.days.Add(day);
            }
        }
    }
}
