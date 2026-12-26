using System;
using System.Globalization;
using System.Linq;
using Aib.Progress;
using UnityEngine.UIElements;

namespace Aib.UI
{
    /// <summary>
    /// The learner's page: minutes against the small daily goal, what the last week brought, totals,
    /// a calendar of days (lesson, only review, only opened), and the sound and vibration switches.
    /// </summary>
    public class ProfileScreen : VisualElement, IBackHandler
    {
        static readonly CultureInfo Digits = CultureInfo.InvariantCulture;
        static readonly string[] Months =
        {
            "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
            "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь",
        };
        static readonly string[] MonthsOf =
        {
            "января", "февраля", "марта", "апреля", "мая", "июня",
            "июля", "августа", "сентября", "октября", "ноября", "декабря",
        };
        static readonly string[] Weekdays = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };

        readonly AppRoot _app;
        readonly DateTime _now = DateTime.Now;
        readonly VisualElement _calendar = Ui.Box("card");
        DateTime _month;

        public ProfileScreen(AppRoot app)
        {
            _app = app;
            AddToClassList("screen");
            Add(Ui.TopBar("Мой прогресс", app.ShowHome));
            var scroll = Ui.Scroll("grow");
            var content = Ui.Box("profile");
            scroll.Add(content);
            Add(scroll);

            var left = Ui.Box("profile-column");
            left.Add(TodayCard());
            left.Add(WeekCard());
            left.Add(TotalCard());
            content.Add(left);

            var right = Ui.Box("profile-column");
            _month = new DateTime(_now.Year, _now.Month, 1);
            ShowMonth();
            right.Add(_calendar);
            right.Add(Settings());
            content.Add(right);
        }

        public void OnBack() => _app.ShowHome();

        VisualElement TodayCard()
        {
            var card = Ui.Box("card");
            float seconds = _app.Today.seconds;
            int minutes = (int)(seconds / 60);
            bool reached = minutes >= ActivityLog.GoalMinutes;
            card.Add(Ui.Label("Сегодня", "card-title"));
            card.Add(Ui.Label(reached ? $"{ActivityLog.Duration(seconds)} ✓" : $"{minutes} из {ActivityLog.GoalMinutes} минут", "big-number"));
            var bar = Ui.Box("progress");
            var fill = Ui.Box("progress-fill");
            fill.style.width = Length.Percent(Math.Min(100, 100 * seconds / 60 / ActivityLog.GoalMinutes));
            fill.EnableInClassList("reached", reached);
            bar.Add(fill);
            card.Add(bar);
            int streak = ActivityLog.Streak(_app.Progress, _now);
            card.Add(Ui.Label(
                streak >= 2 ? $"🔥 {ActivityLog.Plural(streak, "день", "дня", "дней")} подряд"
                : reached ? "Норма на сегодня есть!"
                : $"{ActivityLog.GoalMinutes} минут в день достаточно, чтобы двигаться вперёд.", "muted", "wrap", "card-note"));
            return card;
        }

        /// <summary>The point of the page: so little time, and this is what it gave.</summary>
        VisualElement WeekCard()
        {
            var card = Ui.Box("card");
            card.Add(Ui.Label("За последние 7 дней", "card-title"));
            var week = ActivityLog.Sum(_app.Progress, _now, 7);

            var chart = Ui.Box("chart");
            var days = Enumerable.Range(0, 7).Select(i => _now.Date.AddDays(i - 6)).ToList();
            float most = Math.Max(ActivityLog.GoalMinutes * 60, days.Max(d => _app.Progress.Find(d)?.seconds ?? 0));
            foreach (var d in days)
            {
                float s = _app.Progress.Find(d)?.seconds ?? 0;
                var column = Ui.Box("chart-column");
                column.Add(Ui.Label(s >= 30 ? ActivityLog.Minutes(s).ToString(Digits) : "", "chart-value"));
                var bar = Ui.Box("chart-bar");
                bar.style.height = Math.Max(4, 110 * s / most);
                bar.EnableInClassList("reached", s >= ActivityLog.GoalMinutes * 60);
                column.Add(bar);
                column.Add(Ui.Label(Weekdays[WeekdayIndex(d)], "chart-day"));
                chart.Add(column);
            }
            card.Add(chart);

            var gained = new[]
            {
                week.letters > 0 ? "+" + ActivityLog.Plural(week.letters, "буква", "буквы", "букв") : null,
                week.words > 0 ? "+" + ActivityLog.Plural(week.words, "слово", "слова", "слов") : null,
                week.texts > 0 ? "+" + ActivityLog.Plural(week.texts, "текст", "текста", "текстов") : null,
            }.Where(x => x != null).ToList();
            if (gained.Count > 0)
            {
                card.Add(Ui.Label(string.Join("   ", gained), "gained"));
                if (week.seconds >= 60)
                    card.Add(Ui.Label($"И на это ушло всего {ActivityLog.Duration(week.seconds)}.", "muted", "center"));
            }
            else
                card.Add(Ui.Label("Пройдите урок — здесь появится, сколько букв и слов вы выучили.", "muted", "center"));
            return card;
        }

        VisualElement TotalCard()
        {
            var card = Ui.Box("card");
            card.Add(Ui.Label("За всё время", "card-title"));
            var p = _app.Progress;
            var total = ActivityLog.Sum(p.days);
            int letters = _app.Course.Lessons.Where(l => p.Result(l.day) != null).Sum(l => l.newLetters.Count);
            int words = p.items.Count(i => !i.key.StartsWith("l:"));
            var grid = Ui.Box("totals");
            void Cell(string value, string name)
            {
                var cell = Ui.Box("total");
                cell.Add(Ui.Label(value, "total-value"));
                cell.Add(Ui.Label(name, "total-name"));
                grid.Add(cell);
            }
            Cell(total.seconds >= 30 ? ActivityLog.Duration(total.seconds) : "0 мин", "потрачено на армянский");
            int average = ActivityLog.AverageMinutes(p);
            Cell(average > 0 ? $"{average} мин" : "—", "в среднем за день занятий");
            Cell($"{letters} из {_app.Course.Letters.Count}", "букв изучено");
            Cell(words.ToString(Digits), "слов в памяти");
            card.Add(grid);
            return card;
        }

        // ---------- calendar ----------

        static int WeekdayIndex(DateTime d) => ((int)d.DayOfWeek + 6) % 7; // Monday first

        void ShowMonth()
        {
            _calendar.Clear();
            var first = _app.Progress.days.Count > 0 ? DayUnlock.Parse(_app.Progress.days.Min(d => d.date)) : _now;
            var head = Ui.Box("calendar-head");
            var previous = Ui.Button("‹", () => { _month = _month.AddMonths(-1); ShowMonth(); }, "btn-ghost", "calendar-arrow");
            previous.visible = _month > new DateTime(first.Year, first.Month, 1);
            var next = Ui.Button("›", () => { _month = _month.AddMonths(1); ShowMonth(); }, "btn-ghost", "calendar-arrow");
            next.visible = _month < new DateTime(_now.Year, _now.Month, 1);
            head.Add(previous);
            head.Add(Ui.Label($"{Months[_month.Month - 1]} {_month.Year}", "card-title", "calendar-title"));
            head.Add(next);
            _calendar.Add(head);

            var grid = Ui.Box("calendar");
            // One row per week, seven equal cells in each.
            VisualElement row = null;
            int cells = 0;
            void AddCell(VisualElement cell)
            {
                if (cells++ % 7 == 0) grid.Add(row = Ui.Box("calendar-row"));
                cell.AddToClassList("calendar-cell");
                row.Add(cell);
            }
            foreach (var w in Weekdays) AddCell(Ui.Label(w, "calendar-weekday"));
            for (int i = 0; i < WeekdayIndex(_month); i++) AddCell(Ui.Box());
            var info = Ui.Label("Нажмите на день, чтобы узнать подробнее.", "muted", "center", "calendar-info");
            for (var d = _month; d.Month == _month.Month; d = d.AddDays(1))
            {
                var date = d;
                var activity = _app.Progress.Find(d);
                var mark = ActivityLog.Mark(activity);
                var cell = Ui.Button(d.Day.ToString(Digits), () => info.text = Describe(date, activity),
                    "calendar-day", "mark-" + mark.ToString().ToLowerInvariant());
                cell.EnableInClassList("today", d == _now.Date);
                if (d > _now.Date) cell.SetEnabled(false);
                AddCell(cell);
            }
            while (cells % 7 != 0) AddCell(Ui.Box());
            _calendar.Add(grid);
            var legend = Ui.Box("legend");
            foreach (var (cls, name) in new[] { ("mark-lesson", "урок"), ("mark-review", "повторение или чтение"), ("mark-opened", "просто зашли") })
            {
                var item = Ui.Box("legend-item");
                item.Add(Ui.Box("legend-dot", cls));
                item.Add(Ui.Label(name, "legend-name"));
                legend.Add(item);
            }
            _calendar.Add(legend);
            _calendar.Add(info);
        }

        static string Describe(DateTime date, DayActivity a)
        {
            var day = $"{date.Day} {MonthsOf[date.Month - 1]}: ";
            if (a == null) return day + "отдых.";
            var parts = new[]
            {
                a.lessons > 0 ? "урок" : null,
                a.reviews > 0 ? "повторение" : null,
                a.texts > 0 ? "чтение" : null,
                a.letters > 0 ? "+" + ActivityLog.Plural(a.letters, "буква", "буквы", "букв") : null,
                a.words > 0 ? "+" + ActivityLog.Plural(a.words, "слово", "слова", "слов") : null,
                a.seconds >= 30 ? ActivityLog.Duration(a.seconds) : null,
            }.Where(x => x != null).ToList();
            return day + (parts.Count > 0 ? string.Join(", ", parts) : "вы заглянули") + ".";
        }

        // ---------- switches ----------

        VisualElement Settings()
        {
            var card = Ui.Box("card");
            card.Add(Switch("Звуки ответов", _app.Progress.sounds, on =>
            {
                _app.Progress.sounds = on;
                _app.ApplyFeedbackSettings();
                _app.Audio.Effect("right");
            }));
            if (Haptics.Supported)
                card.Add(Switch("Вибрация", _app.Progress.vibration, on =>
                {
                    _app.Progress.vibration = on;
                    _app.ApplyFeedbackSettings();
                    Haptics.Right();
                }));
            return card;
        }

        Toggle Switch(string name, bool value, Action<bool> changed)
        {
            var toggle = new Toggle(name) { value = value };
            toggle.AddToClassList("switch");
            toggle.RegisterValueChangedCallback(e =>
            {
                changed(e.newValue);
                _app.SaveProgress();
            });
            return toggle;
        }
    }
}
