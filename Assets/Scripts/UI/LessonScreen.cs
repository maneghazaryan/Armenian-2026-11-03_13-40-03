using System;
using System.Collections.Generic;
using System.Linq;
using Aib.Data;
using Aib.Lesson;
using UnityEngine.UIElements;

namespace Aib.UI
{
    /// <summary>What a lesson screen plays: a day's lesson or a review.</summary>
    public class LessonPlan
    {
        public string Heading;
        public string Title;
        public string Intro;
        /// <summary>Letters introduced on this page, shown big on the first page.</summary>
        public List<LetterData> Letters;
        public List<Exercise> Exercises;
        /// <summary>Saves the outcome and returns summary lines for the result screen.</summary>
        public Func<LessonSession, IEnumerable<string>> Finish;
        /// <summary>Optional follow-up offered on the result screen, e.g. the next part of the day.</summary>
        public string NextLabel;
        public Action Next;
    }

    /// <summary>Plays a lesson or review exercise by exercise, then shows the result.</summary>
    public class LessonScreen : VisualElement, IBackHandler
    {
        readonly AppRoot _app;
        readonly LessonPlan _plan;
        readonly LessonSession _session;
        readonly VisualElement _progressFill;
        readonly ScrollView _body;
        /// <summary>Holds the drawing exercises outside the scroll view, so a finger stroke draws instead of scrolling.</summary>
        readonly VisualElement _stage;
        readonly VisualElement _footer;
        readonly Button _back;
        bool _hadMistake;
        int _inARow; // right at the first try, one after another

        public LessonScreen(AppRoot app, LessonPlan plan)
        {
            _app = app;
            _plan = plan;
            AddToClassList("screen");
            _session = new LessonSession(plan.Exercises);

            var top = Ui.Box("topbar");
            _back = Ui.Button("‹", OnBack, "btn-back", "btn-back-round");
            top.Add(_back);
            var bar = Ui.Box("progress", "grow");
            _progressFill = Ui.Box("progress-fill");
            bar.Add(_progressFill);
            top.Add(bar);
            top.Add(Ui.Button("✕", app.ShowHome, "btn-icon", "gap-left"));
            Add(top);

            // Scrolls when a card grows (hints, deep explanations), so nothing hides under the footer.
            // Short content stays vertically centred: the content is at least as tall as the viewport.
            _body = Ui.Scroll("grow");
            _body.contentContainer.AddToClassList("lesson-body");
            _body.contentViewport.RegisterCallback<GeometryChangedEvent>(e =>
                _body.contentContainer.style.minHeight = e.newRect.height);
            Add(_body);
            _stage = Ui.Box("draw-stage", "grow");
            Add(_stage);
            _footer = Ui.Box("lesson-footer");
            Add(_footer);

            ShowIntro();
        }

        /// <summary>One step back: previous exercise, or the intro from the first one.</summary>
        public void OnBack()
        {
            if (_session.IsFinished) return; // already saved; the result screen only leads home
            if (_session.CanGoBack)
            {
                _session.Back();
                ShowCurrent();
            }
            else if (_back.visible) ShowIntro();
            else _app.ShowHome();
        }

        void ShowIntro()
        {
            _back.visible = false;
            ClearBody();
            _body.Add(Ui.Label(_plan.Heading, "muted", "center"));
            _body.Add(Ui.Label(_plan.Title, "title", "center"));
            if (_plan.Letters != null && _plan.Letters.Count > 0)
            {
                // The day's new letters at a glance: glyph, sound and picture.
                var row = Ui.Box("intro-letters");
                foreach (var letter in _plan.Letters)
                {
                    var tile = Ui.Box("intro-letter");
                    tile.Add(LetterLines.Build(letter.upper + letter.lower, 72, "glyph"));
                    tile.Add(Ui.Label($"[{letter.ru}]", "intro-sound"));
                    var picture = LetterPicture.Build(letter, 90);
                    if (picture != null) { picture.AddToClassList("intro-picture"); tile.Add(picture); }
                    else if (!string.IsNullOrEmpty(letter.pic)) tile.Add(Ui.Label(letter.pic, "intro-pic"));
                    row.Add(tile);
                }
                _body.Add(row);
            }
            _body.Add(Ui.Label(_plan.Intro, "body", "center"));
            SetFooter(null, "Поехали!", ShowCurrent);
        }

        void ShowCurrent()
        {
            _progressFill.style.width = Length.Percent(100f * _session.Index / _session.Total);
            if (_session.IsFinished)
            {
                ShowResult();
                return;
            }

            _back.visible = true;
            _hadMistake = false;
            ClearBody();
            _footer.Clear();
            _footer.RemoveFromClassList("feedback");
            var ex = _session.Current;
            switch (ex.Kind)
            {
                case ExerciseKind.LetterIntro: ShowLetterIntro(ex); break;
                case ExerciseKind.TraceLetter:
                case ExerciseKind.DrawLetter: ShowDraw(ex); break;
                case ExerciseKind.WordIntro: ShowWordIntro(ex); break;
                case ExerciseKind.PickLetter: ShowPickLetter(ex); break;
                case ExerciseKind.MatchCase: ShowMatchCase(ex); break;
                case ExerciseKind.ReadPickTranslation: ShowReadPick(ex); break;
                case ExerciseKind.MeaningPickWord: ShowMeaningPick(ex); break;
                case ExerciseKind.MixedText: ShowMixedText(ex); break;
                case ExerciseKind.ListenPickWord: ShowListenPick(ex); break;
                case ExerciseKind.BuildWord: ShowBuildWord(ex); break;
                case ExerciseKind.Phrase: ShowPhrase(ex); break;
                case ExerciseKind.Explain: ShowExplain(ex); break;
                case ExerciseKind.FillGap: ShowFillGap(ex); break;
                case ExerciseKind.BuildSentence: ShowBuildSentence(ex); break;
            }
            // Drawing stays still: the finger may already be on the pad.
            if (_stage.childCount == 0) Motion.SlideIn(_body.contentContainer);
        }

        void Next()
        {
            _session.Complete(_hadMistake);
            ShowCurrent();
        }

        // ---------- exercises ----------

        void ShowLetterIntro(Exercise ex)
        {
            _body.Add(Ui.Label("Новая буква", "muted", "center"));
            _body.Add(LetterCard.Build(_app, ex.Letter));
            if (ex.UseAudio) _app.Audio.Play(ex.Letter.AudioId);
            SetFooter(null, "Дальше", Next);
        }

        /// <summary>
        /// Trace the letter over a faint sample, or write it from memory. A wrong drawing from memory
        /// counts as a mistake, then the sample appears and the letter is traced instead.
        /// </summary>
        void ShowDraw(Exercise ex)
        {
            bool tracing = ex.Kind == ExerciseKind.TraceLetter;
            var key = GlyphStore.Key(ex.Letter, ex.Shown);
            var mask = GlyphStore.Mask(key);
            bool capital = ex.Shown == ex.Letter.upper && ex.Shown != ex.Letter.lower;
            var form = capital ? "большую (заглавную)" : "маленькую (строчную)";
            int failedTraces = 0;

            _body.style.display = DisplayStyle.None;
            _stage.style.display = DisplayStyle.Flex;
            var prompt = Ui.Label(tracing ? $"Обведите {form} букву {ex.Shown}" : $"Напишите по памяти {form} букву", "prompt");
            _stage.Add(prompt);
            if (!tracing) _stage.Add(Ui.Label($"звук [{ex.Letter.ru}] · буква «{ex.Letter.nameRu}»", "draw-sound"));
            var pad = new DrawPad(GlyphStore.Guide(key), GlyphStore.Lines(key)) { GuideVisible = tracing };
            _stage.Add(pad);
            var note = Ui.Label("", "draw-note");
            _stage.Add(note);
            var tools = Ui.Box("draw-tools");
            tools.Add(Ui.Button("Стереть", pad.Erase, "btn-ghost", "small"));
            Button forgot = null;
            if (!tracing)
            {
                forgot = Ui.Button("Не помню — показать", () =>
                {
                    _hadMistake = true;
                    ToTracing("Вот она. Обведите её по образцу.");
                }, "btn-ghost", "small");
                tools.Add(forgot);
            }
            _stage.Add(tools);
            SetFooter(null, "Проверить", Check);

            void ToTracing(string message)
            {
                tracing = true;
                pad.Erase();
                pad.GuideVisible = true;
                forgot?.RemoveFromHierarchy();
                prompt.text = Ui.Mark($"Обведите букву {ex.Shown} по образцу");
                note.text = message;
            }

            void Check()
            {
                if (pad.IsEmpty)
                {
                    note.text = tracing ? "Ведите пальцем или мышью по светлой букве." : "Напишите букву пальцем или мышью.";
                    return;
                }
                if (mask == null || DrawingCheck.Passes(pad.Strokes, mask, fromMemory: !tracing))
                {
                    pad.GuideVisible = true;
                    pad.pickingMode = PickingMode.Ignore;
                    tools.visible = false;
                    note.text = "";
                    Motion.Pop(pad, 0.05f);
                    if (ex.UseAudio) _app.Audio.Play(ex.Letter.AudioId);
                    ShowFeedback($"{ex.Letter.upper} {ex.Letter.lower} — звук [{ex.Letter.ru}]");
                    return;
                }
                Wrong(pad);
                if (ex.Kind == ExerciseKind.DrawLetter && !_hadMistake)
                {
                    _hadMistake = true;
                    ToTracing("Не совсем так. Посмотрите на образец и обведите букву.");
                    return;
                }
                failedTraces++;
                pad.Erase();
                note.text = "Ещё раз: ведите линию прямо по светлой букве.";
                if (failedTraces >= 2)
                {
                    SetFooter(null, "Проверить", Check);
                    _footer.Add(Ui.Button("Пропустить", Next, "btn-ghost", "small"));
                }
            }
        }

        void ShowWordIntro(Exercise ex)
        {
            _body.Add(Ui.Label(ex.Review ? "Вы уже знаете это слово" : "Новое слово", "muted", "center"));
            var card = Ui.Box("letter-card");
            // Not every word is worth learning for everyone: this one leaves lessons and review.
            // Kept at the top of the card, far from «Дальше», so it is not pressed by accident.
            card.Add(Ui.Button("Не учить это слово", () =>
            {
                _app.RemoveWord(ex.Word.Key);
                _session.Drop(ex.Word);
                ShowCurrent();
            }, "btn-ghost", "small", "word-remove"));
            var emoji = Ui.Label(ex.Word.emoji ?? "", "emoji-big").Playful();
            card.Add(emoji);
            Motion.PopIn(emoji, 0.1f);
            card.Add(Ui.Label(ex.Word.hy, "word-big"));
            card.Add(Ui.Label($"[{ex.Word.tr}]", "hint"));
            card.Add(Ui.Label(ex.Word.ru, "title", "center"));
            if (!string.IsNullOrEmpty(ex.Word.note))
                card.Add(Ui.Label(ex.Word.note, "look"));
            if (ex.UseAudio)
            {
                card.Add(PlayButton(ex.Word.AudioId, autoplay: true));
            }
            _body.Add(card);
            _body.Add(Ui.Label(ex.Review ? "Вспомните, как оно читается, и прочитайте вслух." : "Прочитайте слово вслух по буквам, потом целиком.", "muted", "center"));
            SetFooter(null, "Дальше", Next);
        }

        void ShowExplain(Exercise ex)
        {
            _body.Add(Ui.Label("Как это устроено", "muted", "center"));
            var card = Ui.Box("explain-card");
            foreach (var para in ex.Shown.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                card.Add(Ui.Label(para, "explain-text", "wrap"));
            _body.Add(card);
            SetFooter(null, "Понятно", Next);
        }

        void ShowFillGap(Exercise ex)
        {
            _body.Add(Ui.Label("Какое слово пропущено?", "prompt"));
            _body.Add(Ui.Label(ex.Shown, "word-big", "wrap"));
            if (!string.IsNullOrEmpty(ex.Word.ru)) _body.Add(Ui.Label(ex.Word.ru, "body", "center"));
            AddOptions(ex, "option-word", o => o, extra: ExerciseBuilder.GapFull(ex.Word.hy));
        }

        /// <summary>Tap the words in order; a wrong word shakes.</summary>
        void ShowBuildSentence(Exercise ex)
        {
            _body.Add(Ui.Label("Соберите предложение", "prompt"));
            _body.Add(Ui.Label(ex.Word.ru, "title", "center", "wrap"));
            var target = ExerciseBuilder.SentenceWords(ex.Word.hy);
            var built = Ui.Label("…", "sentence-built", "wrap");
            _body.Add(built);
            var tiles = Ui.Box("tiles");
            var done = new List<string>();
            foreach (var w in ex.Options)
            {
                Button tile = null;
                tile = Ui.Button(w, () =>
                {
                    if (done.Count >= target.Count) return;
                    if (w == target[done.Count])
                    {
                        done.Add(w);
                        tile.SetEnabled(false);
                        built.text = Ui.Mark(string.Join(" ", done));
                        built.AddToClassList("hy");
                        if (done.Count < target.Count) _app.Audio.Effect("pop");
                        else ShowFeedback(ex.Word.hy + "\n" + ex.Word.tr);
                    }
                    else
                    {
                        _hadMistake = true;
                        Wrong(tile);
                    }
                }, "tile", "tile-word");
                tiles.Add(tile);
            }
            _body.Add(tiles);
        }

        void ShowPickLetter(Exercise ex)
        {
            if (ex.UseAudio)
            {
                _body.Add(Ui.Label("Какую букву вы слышите?", "prompt"));
                _body.Add(PlayButton(ex.Letter.AudioId, autoplay: true));
            }
            else
            {
                _body.Add(Ui.Label("Какая буква читается как", "prompt"));
                _body.Add(Ui.Label($"[{ex.Letter.ru}]", "glyph-md"));
            }
            AddOptions(ex, "option-glyph", o => o);
        }

        void ShowMatchCase(Exercise ex)
        {
            bool fromCapital = ex.Shown == ex.Letter.upper;
            _body.Add(Ui.Label(fromCapital ? "Найдите маленькую (строчную) пару" : "Найдите большую (заглавную) пару", "prompt"));
            _body.Add(LetterLines.Build(ex.Shown, 180, "glyph"));
            var pair = $"{ex.Letter.upper} {ex.Letter.lower} — звук [{ex.Letter.ru}]";
            AddOptions(ex, "option-glyph", o => o, extra: pair);
        }

        void ShowReadPick(Exercise ex)
        {
            _body.Add(Ui.Label("Прочитайте слово", "prompt"));
            _body.Add(Ui.Label(ex.Shown ?? ex.Word.hy, "word-big"));
            var hint = Ui.Label("", "hint");
            _body.Add(Ui.Button("Подсказка", () => hint.text = ex.Word.tr, "btn-ghost", "small"));
            _body.Add(hint);
            AddOptions(ex, "option-text", o => o, () =>
            {
                hint.text = ex.Word.tr;
                if (ex.UseAudio) _app.Audio.Play(ex.Word.AudioId);
            });
        }

        void ShowMeaningPick(Exercise ex)
        {
            _body.Add(Ui.Label("Как это по-армянски?", "prompt"));
            _body.Add(Ui.Label($"{ex.Word.emoji} {ex.Word.ru}", "title", "center"));
            AddOptions(ex, "option-word", o => o, () =>
            {
                if (ex.UseAudio) _app.Audio.Play(ex.Word.AudioId);
            });
        }

        /// <summary>A Russian sentence with the known sounds in Armenian letters; the plain text can be revealed.</summary>
        void ShowMixedText(Exercise ex)
        {
            _body.Add(Ui.Label("Прочитайте вслух", "prompt"));
            _body.Add(Ui.Label("Армянские буквы — красные и жирные, русские — обычные.", "muted", "center"));
            _body.Add(Ui.Label(ex.Shown, "mixed-text"));
            var plain = Ui.Label(ex.Answer, "body", "center", "plain-text");
            plain.style.display = DisplayStyle.None;
            _body.Add(Ui.Button("Проверить себя", () => plain.style.display = DisplayStyle.Flex, "btn-ghost", "small"));
            _body.Add(plain);
            SetFooter(null, "Дальше", Next);
        }

        void ShowListenPick(Exercise ex)
        {
            _body.Add(Ui.Label("Что вы слышите?", "prompt"));
            _body.Add(PlayButton(ex.Word.AudioId, autoplay: true));
            AddOptions(ex, "option-word", o => o);
        }

        void ShowBuildWord(Exercise ex)
        {
            _body.Add(Ui.Label("Соберите слово", "prompt"));
            _body.Add(Ui.Label($"{ex.Word.emoji} {ex.Word.ru}", "title", "center"));
            if (ex.UseAudio) _body.Add(PlayButton(ex.Word.AudioId, autoplay: false));

            var target = ArmenianText.Tokenize(ex.Word.hy);
            var slots = Ui.Box("slots");
            var slotLabels = target.Select(_ =>
            {
                var s = Ui.Label("", "slot");
                slots.Add(s);
                return s;
            }).ToList();
            _body.Add(slots);

            var tiles = Ui.Box("tiles");
            int pos = 0;
            foreach (var glyph in ex.Options)
            {
                Button tile = null;
                tile = Ui.Button(glyph, () =>
                {
                    if (pos >= target.Count) return;
                    if (glyph == target[pos])
                    {
                        slotLabels[pos].text = pos == 0 ? Capitalize(ex.Word.hy, glyph) : glyph;
                        slotLabels[pos].AddToClassList("filled");
                        Motion.Pop(slotLabels[pos], 0.2f);
                        tile.SetEnabled(false);
                        pos++;
                        if (pos < target.Count) _app.Audio.Effect("pop");
                        else
                        {
                            if (ex.UseAudio) _app.Audio.Play(ex.Word.AudioId);
                            ShowFeedback(ex.Word.hy + " — " + ex.Word.tr);
                        }
                    }
                    else
                    {
                        _hadMistake = true;
                        Wrong(tile);
                    }
                }, "tile");
                tiles.Add(tile);
            }
            _body.Add(tiles);
        }

        void ShowPhrase(Exercise ex)
        {
            _body.Add(Ui.Label("Прочитайте вслух", "prompt"));
            _body.Add(Ui.Label(ex.Word.hy, "word-big"));
            var reveal = Ui.Box("phrase-reveal");
            reveal.Add(Ui.Label(ex.Word.tr, "hint"));
            reveal.Add(Ui.Label(ex.Word.ru, "body", "center"));
            reveal.style.display = DisplayStyle.None;
            _body.Add(Ui.Button("Показать перевод", () => reveal.style.display = DisplayStyle.Flex, "btn-ghost", "small"));
            _body.Add(reveal);
            if (ex.UseAudio) _body.Add(PlayButton(ex.Word.AudioId, autoplay: false));
            SetFooter(null, "Дальше", Next);
        }

        // ---------- shared pieces ----------

        void AddOptions(Exercise ex, string optionClass, Func<string, string> label, Action onAnswered = null, string extra = null)
        {
            var box = Ui.Box("options");
            foreach (var option in ex.Options)
            {
                Button b = null;
                b = Ui.Button(label(option), () =>
                {
                    bool correct = option == ex.Answer;
                    if (!correct)
                    {
                        _hadMistake = true;
                        b.AddToClassList("wrong");
                        b.SetEnabled(false);
                        Wrong(b);
                        return;
                    }
                    b.AddToClassList("right");
                    Motion.Pop(b);
                    box.SetEnabled(false);
                    onAnswered?.Invoke();
                    ShowFeedback(extra);
                }, "option", optionClass);
                box.Add(b);
            }
            _body.Add(box);
        }

        Button PlayButton(string audioId, bool autoplay)
        {
            if (autoplay) _app.Audio.Play(audioId);
            return Ui.Button("🔊", () => _app.Audio.Play(audioId), "btn-play");
        }

        /// <summary>A wrong answer can be felt: the element shakes, a low sound, two short vibrations.</summary>
        void Wrong(VisualElement e)
        {
            _inARow = 0;
            Shake(e);
            _app.Audio.Effect("wrong");
            Haptics.Wrong();
        }

        /// <summary>This many right answers in a row get a special line and sound, then every time again.</summary>
        const int Combo = 5;

        void ShowFeedback(string extra)
        {
            _inARow = _hadMistake ? 0 : _inARow + 1;
            bool combo = _inARow > 0 && _inARow % Combo == 0;
            _app.Audio.Effect(combo ? "combo" : "right");
            Haptics.Right();
            var text = _hadMistake ? "Получилось! Повторим ещё раз в конце." : combo ? $"🔥 Верно! {_inARow} подряд!" : "Верно!";
            if (!string.IsNullOrEmpty(extra)) text += "\n" + extra;
            SetFooter(text, "Дальше", Next);
        }

        void SetFooter(string message, string buttonText, Action onClick)
        {
            _footer.Clear();
            _footer.EnableInClassList("feedback", message != null);
            if (message != null) _footer.Add(Ui.Label(message, "feedback-text"));
            _footer.Add(Ui.Button(buttonText, onClick, "btn-primary", "wide"));
        }

        void ShowResult()
        {
            var lines = _plan.Finish(_session).ToList();
            _back.visible = false;
            ClearBody();
            _body.Add(Ui.Label("Готово!", "title", "center"));
            _app.Audio.Effect("done");
            int stars = Progress.DayUnlock.Stars(_session.Mistakes);
            var row = Ui.Box("result-row");
            for (int i = 0; i < 3; i++)
            {
                var star = Ui.Label(i < stars ? "★" : "☆", "result-stars");
                row.Add(star);
                bool earned = i < stars;
                Motion.PopIn(star, 0.5f + 0.25f * i, () => { if (earned) _app.Audio.Effect("star"); });
            }
            _body.Add(row);
            foreach (var line in lines)
                _body.Add(Ui.Label(line, "body", "center"));
            int minutes = (int)(_app.Today.seconds / 60);
            if (minutes > 0)
                _body.Add(Ui.Label("Сегодня вы занимаетесь " + Aib.Progress.ActivityLog.Plural(minutes, "минуту", "минуты", "минут") + ".", "muted", "center"));
            Add(new Confetti());
            SetFooter(null, "На главную", _app.ShowHome);
            if (_plan.Next != null)
            {
                _footer.Q<Button>().RemoveFromClassList("btn-primary");
                _footer.Q<Button>().AddToClassList("btn-secondary");
                _footer.Insert(0, Ui.Button(_plan.NextLabel, _plan.Next, "btn-primary", "wide"));
            }
        }

        void ClearBody()
        {
            _body.Clear();
            _body.scrollOffset = UnityEngine.Vector2.zero;
            _body.style.display = DisplayStyle.Flex;
            _stage.Clear();
            _stage.style.display = DisplayStyle.None;
        }

        static string Capitalize(string word, string glyph) =>
            char.IsUpper(word[0]) ? word.Substring(0, glyph.Length) : glyph;

        void Shake(VisualElement e)
        {
            Motion.Shake(e);
            e.AddToClassList("shake");
            schedule.Execute(() => e.RemoveFromClassList("shake")).StartingIn(350);
        }
    }
}
