#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>One movement of a part. Say what changes and leave out the rest: { part: "chest", size: 1.2, seconds: 0.2 }. All of it is measured from where the designer put the part: x and y 0, size 1, turn 0 is that place.</summary>
    [Guest]
    public partial struct Step
    {
        /// <summary>A part of the window. Nothing: the whole window.</summary>
        public string? Part;

        /// <summary>So far to the right and up from its place.</summary>
        public double? X,
            Y;

        /// <summary>To where this other part of the window is, such as a counter. x and y come on top.</summary>
        public string? To;

        /// <summary>1 is as large as it was made.</summary>
        public double? Size;

        /// <summary>In degrees, to the left.</summary>
        public double? Turn;

        /// <summary>0 cannot be seen, 1 is as it was made.</summary>
        public double? Alpha;

        /// <summary>How long it takes. Nothing: it is there at once.</summary>
        public double? Seconds;

        /// <summary>Nothing: smooth.</summary>
        public Way? Ease;

        /// <summary>So many seconds before it begins.</summary>
        public double? Wait;

        /// <summary>Begins with the step before, and not after it.</summary>
        public bool? Together;
    }

    // Movement of windows: told once, and C# does the rest.
    public sealed partial class Windows
    {
        const int MostSteps = 200;

        // A step on its way. What it does not change is null.
        sealed class Act
        {
            public Part Part = null!;
            public Part? To;
            public Step Step;
            public float Start,
                Length;
            public bool HasBegun;
            public Tween? X,
                Y,
                Size,
                Turn,
                Alpha;
        }

        // The steps of one call, or a clip.
        sealed class Playing
        {
            public Window Window = null!;
            public List<Act> Acts = new List<Act>();
            public float Clock,
                End;
            public int Times; // left to play. 0: until the window closes
            public Animator? Animator;
            public string Clip = "";
            public TaskCompletionSource<bool>? Done;
        }

        readonly List<Playing> plays = new List<Playing>();

        /// <summary>Moves parts, one step after the other, and the script goes on at once. times: how often, and 0 is until the window closes.</summary>
        public void Move(int window, Step[] steps, int times = 1)
        {
            Begin(window, steps, times);
        }

        /// <summary>The same, and waits for the end: await windows.play(..) in JavaScript, the plain call in Lua. False: the window was closed before.</summary>
        public Task<bool> Play(int window, Step[] steps, int times = 1)
        {
            Playing p = Begin(window, steps, times);
            p.Done = new TaskCompletionSource<bool>();
            return p.Done.Task;
        }

        Playing Begin(int window, Step[] steps, int times)
        {
            Window w = Get(window);
            if (steps.Length > MostSteps)
                throw new ArgumentException(steps.Length + " steps, and " + MostSteps + " are the most");
            var p = new Playing { Window = w, Times = Math.Max(0, times) };
            float before = 0; // where the step before begins
            foreach (Step s in steps)
            {
                float start = (s.Together == true ? before : p.End) + Checked(s.Wait ?? 0),
                    length = Checked(s.Seconds ?? 0);
                p.Acts.Add(
                    new Act
                    {
                        Part = Moving(window, s.Part),
                        To = s.To == null ? null : Moving(window, s.To),
                        Step = s,
                        Start = start,
                        Length = length,
                    }
                );
                foreach (double? value in new[] { s.X, s.Y, s.Size, s.Turn, s.Alpha })
                    Checked(value ?? 0);
                before = start;
                p.End = Math.Max(p.End, start + length);
            }
            // A game that goes round and round in no time would never end.
            if (times != 1 && p.End < 0.05f)
                throw new ArgumentException("steps that are played more than once take some time");
            plays.Add(p);
            // What takes no time is done before the window is drawn.
            Go(p, 0);
            return p;
        }

        Part Moving(int window, string? name)
        {
            Part p = Find(window, name ?? "");
            return p.At != null
                ? p
                : throw new InvalidOperationException("the part " + name + " is no Unity UI: it cannot move");
        }

        static float Checked(double value)
        {
            if (!(Math.Abs(value) <= 1e6))
                throw new ArgumentException("not a number that a movement can take: " + value);
            return (float)value;
        }

        /// <summary>Plays a clip of an Animator or an Animation that the designer put on a part, and waits for its end. An empty part is the window. False: the window was closed before.</summary>
        public Task<bool> Clip(int window, string part, string name)
        {
            Part p = Find(window, part);
            var play = new Playing
            {
                Window = Get(window),
                Clip = name,
                Times = 1,
                Done = new TaskCompletionSource<bool>(),
            };
            var animator = p.Object.GetComponent<Animator>();
            var old = p.Object.GetComponent<Animation>();
            if (animator != null && animator.HasState(0, Animator.StringToHash(name)))
            {
                animator.Play(name, 0, 0);
                play.Animator = animator;
            }
            else if (old != null && old.GetClip(name) != null)
            {
                old.Stop();
                old.Play(name);
                play.End = old.GetClip(name).length;
            }
            else
                throw new InvalidOperationException("the part " + part + " has no clip " + name);
            plays.Add(play);
            return play.Done.Task;
        }

        void Move(float seconds)
        {
            // What a listener adds has its first step in the next frame.
            for (int i = 0, count = plays.Count; i < count; i++)
                Go(plays[i], seconds);
            for (int i = plays.Count - 1; i >= 0; i--)
                if (IsOver(plays[i]))
                {
                    Playing p = plays[i];
                    plays.RemoveAt(i);
                    p.Done?.TrySetResult(true);
                }
        }

        static bool IsOver(Playing p)
        {
            if (p.Animator == null)
                return p.Times == 1 && p.Clock >= p.End;
            // The clip begins one frame after Play. One that goes round is over after its first time.
            AnimatorStateInfo now = p.Animator.GetCurrentAnimatorStateInfo(0);
            return p.Clock > 0.1f && (!now.IsName(p.Clip) || now.normalizedTime >= 1);
        }

        void Go(Playing p, float seconds)
        {
            // Behind its turn it waits with its window.
            if (p.Window.Parts.Root == null || !p.Window.Parts.Root.activeSelf && seconds > 0)
                return;
            p.Clock += seconds;
            foreach (Act a in p.Acts)
                if (p.Clock >= a.Start && a.Part.Object != null)
                {
                    if (!a.HasBegun)
                        Begin(p, a);
                    Set(a, p.Clock - a.Start);
                }
            if (p.Times == 1 || p.Clock < p.End || p.Acts.Count == 0)
                return;
            p.Clock -= p.End;
            p.Times = Math.Max(0, p.Times - 1);
            foreach (Act a in p.Acts)
                a.HasBegun = false;
        }

        // From where the part is now.
        void Begin(Playing p, Act a)
        {
            a.HasBegun = true;
            Part part = a.Part;
            RectTransform its = part.At!;
            Step s = a.Step;
            if (!part.HasHome)
            {
                part.HasHome = true;
                part.Home = its.anchoredPosition;
                part.HomeSize = its.localScale;
                part.HomeTurn = its.localEulerAngles.z;
            }
            Vector2 at = its.anchoredPosition;
            float x = part.Home.x + (float)(s.X ?? 0),
                y = part.Home.y + (float)(s.Y ?? 0);
            if (a.To != null && a.To.Object != null)
            {
                // The other part can hang somewhere else in the window.
                Vector3 there = its.parent.InverseTransformPoint(a.To.At!.position),
                    here = its.localPosition;
                x = at.x + there.x - here.x + (float)(s.X ?? 0);
                y = at.y + there.y - here.y + (float)(s.Y ?? 0);
            }
            bool goes = s.X != null || s.Y != null || a.To != null;
            a.X = goes ? New(a, at.x, x) : null;
            a.Y = goes ? New(a, at.y, y) : null;
            float whole = part.HomeSize.x == 0 ? 1 : part.HomeSize.x;
            a.Size = s.Size == null ? null : New(a, its.localScale.x / whole, (float)s.Size);
            // An angle comes back from Unity as 0 to 360.
            float turned = its.localEulerAngles.z - part.HomeTurn;
            turned -= (float)Math.Round(turned / 360) * 360;
            a.Turn = s.Turn == null ? null : New(a, turned, (float)s.Turn);
            if (s.Alpha != null)
            {
                if (part.Group == null)
                    part.Group =
                        part.Object.GetComponent<CanvasGroup>() is CanvasGroup g && g != null
                            ? g
                            : part.Object.AddComponent<CanvasGroup>();
                a.Alpha = New(a, part.Group.alpha, (float)s.Alpha);
            }
            // The newest one has the part: two that pull at it would make it tremble.
            foreach (Playing other in plays)
            foreach (Act b in other.Acts)
            {
                if (b == a || b.Part.Object != part.Object || other == p && b.Start + b.Length > a.Start)
                    continue;
                if (goes)
                    b.X = b.Y = null;
                b.Size = a.Size == null ? b.Size : null;
                b.Turn = a.Turn == null ? b.Turn : null;
                b.Alpha = a.Alpha == null ? b.Alpha : null;
            }
        }

        static Tween New(Act a, float from, float to)
        {
            return new Tween
            {
                From = from,
                To = to,
                Length = a.Length,
                Way = a.Step.Ease ?? Way.Smooth,
            };
        }

        static float At(Tween t, float seconds)
        {
            t.Time = 0;
            return t.Step(seconds);
        }

        static void Set(Act a, float seconds)
        {
            RectTransform at = a.Part.At!;
            if (a.X != null && a.Y != null)
                at.anchoredPosition = new Vector2(At(a.X, seconds), At(a.Y, seconds));
            if (a.Size != null)
            {
                float size = At(a.Size, seconds);
                Vector3 whole = a.Part.HomeSize;
                at.localScale = new Vector3(whole.x * size, whole.y * size, whole.z);
            }
            if (a.Turn != null)
                at.localEulerAngles = new Vector3(0, 0, a.Part.HomeTurn + At(a.Turn, seconds));
            if (a.Alpha != null && a.Part.Group != null)
                a.Part.Group.alpha = At(a.Alpha, seconds);
        }

        // The window goes, and who waits for its movement hears it.
        void EndMoves(Window w)
        {
            for (int i = plays.Count - 1; i >= 0; i--)
                if (plays[i].Window == w)
                {
                    Playing p = plays[i];
                    plays.RemoveAt(i);
                    p.Done?.TrySetResult(false);
                }
        }
    }
}
#endif
