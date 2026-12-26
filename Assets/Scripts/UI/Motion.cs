using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Aib.UI
{
    /// <summary>Small animations. They never block input, and the element ends in its normal state.</summary>
    public static class Motion
    {
        const string BusyClass = "in-motion"; // turns USS transitions off, they would lag behind

        /// <summary>Calls step with 0..1 over the given seconds, once the element is on screen.</summary>
        static void Run(VisualElement e, float seconds, float delay, Action<float> step, Action done)
        {
            float start = Time.unscaledTime + delay;
            e.AddToClassList(BusyClass);
            step(0);
            IVisualElementScheduledItem item = null;
            item = e.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
                step(t);
                if (t < 1) return;
                item.Pause();
                e.RemoveFromClassList(BusyClass);
                done?.Invoke();
            }).Every(16);
        }

        static void Scale(VisualElement e, float s) => e.style.scale = new Scale(new Vector2(s, s));

        /// <summary>Quick swell and back: a right answer, a tile falling into place.</summary>
        public static void Pop(VisualElement e, float amount = 0.12f) =>
            Run(e, 0.28f, 0, t => Scale(e, 1 + amount * Mathf.Sin(t * Mathf.PI)), () => e.style.scale = StyleKeyword.Null);

        /// <summary>Grows from small with a little overshoot: pictures and stars appearing.</summary>
        public static void PopIn(VisualElement e, float delay = 0, Action started = null)
        {
            bool begun = false;
            Run(e, 0.4f, delay, t =>
            {
                if (t > 0 && !begun) { begun = true; started?.Invoke(); }
                e.style.opacity = Mathf.Clamp01(t * 3);
                float u = t - 1;
                Scale(e, 0.4f + 0.6f * (1 + 2.7f * u * u * u + 1.7f * u * u));
            }, () => { e.style.scale = StyleKeyword.Null; e.style.opacity = StyleKeyword.Null; });
        }

        /// <summary>Side to side: a wrong answer.</summary>
        public static void Shake(VisualElement e) =>
            Run(e, 0.35f, 0, t => e.style.translate = new Translate(12 * (1 - t) * Mathf.Sin(t * Mathf.PI * 6), 0),
                () => e.style.translate = StyleKeyword.Null);

        /// <summary>Swings like a toy when tapped.</summary>
        public static void Wiggle(VisualElement e) =>
            Run(e, 0.6f, 0, t => e.style.rotate = new Rotate(14 * (1 - t) * Mathf.Sin(t * Mathf.PI * 5)),
                () => e.style.rotate = StyleKeyword.Null);

        /// <summary>A new page of the lesson slides in a little and becomes visible.</summary>
        public static void SlideIn(VisualElement e) =>
            Run(e, 0.2f, 0, t =>
            {
                float rest = (1 - t) * (1 - t);
                e.style.opacity = 1 - rest;
                e.style.translate = new Translate(40 * rest, 0);
            }, () => { e.style.opacity = StyleKeyword.Null; e.style.translate = StyleKeyword.Null; });

        /// <summary>Makes a picture swing when tapped.</summary>
        public static T Playful<T>(this T e) where T : VisualElement
        {
            e.RegisterCallback<ClickEvent>(_ => { if (!e.ClassListContains(BusyClass)) Wiggle(e); });
            return e;
        }
    }

    /// <summary>Coloured paper falling over the result screen for a few seconds, then gone.</summary>
    public class Confetti : VisualElement
    {
        struct Piece { public float X, Delay, Speed, Sway, Phase, Size, Spin; public Color Color; }

        const float Seconds = 3.2f;
        static readonly Color[] Colors =
        {
            new Color32(0xF2, 0x8C, 0x38, 255), new Color32(0xB5, 0x33, 0x2E, 255), new Color32(0x5B, 0x8F, 0xC7, 255),
            new Color32(0x5B, 0xAE, 0x6A, 255), new Color32(0xF2, 0xA9, 0x00, 255),
        };

        readonly List<Piece> _pieces = new List<Piece>();
        readonly float _start = Time.unscaledTime;

        public Confetti()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("confetti");
            var rng = new System.Random();
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            for (int i = 0; i < 60; i++)
                _pieces.Add(new Piece
                {
                    X = R(0, 1), Delay = R(0, 0.8f), Speed = R(0.5f, 0.9f), Sway = R(10, 40), Phase = R(0, 6),
                    Size = R(10, 20), Spin = R(3, 9), Color = Colors[i % Colors.Length],
                });
            generateVisualContent += Paint;
            schedule.Execute(() =>
            {
                if (Time.unscaledTime - _start > Seconds) RemoveFromHierarchy();
                else MarkDirtyRepaint();
            }).Every(16);
        }

        void Paint(MeshGenerationContext ctx)
        {
            var size = contentRect.size;
            float time = Time.unscaledTime - _start;
            var p = ctx.painter2D;
            foreach (var c in _pieces)
            {
                float t = time - c.Delay;
                if (t < 0) continue;
                float y = -20 + t * c.Speed * size.y * 0.6f;
                if (y > size.y) continue;
                var centre = new Vector2(c.X * size.x + c.Sway * Mathf.Sin(t * 3 + c.Phase), y);
                float angle = t * c.Spin + c.Phase;
                var side = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * c.Size * 0.5f;
                var up = new Vector2(-side.y, side.x) * 0.55f;
                var color = c.Color;
                color.a = Mathf.Clamp01((Seconds - time) / 0.6f);
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(centre - side - up);
                p.LineTo(centre + side - up);
                p.LineTo(centre + side + up);
                p.LineTo(centre - side + up);
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
