#if WASM_TRIAL
// The five events of tools/scripts in the game DemoGame of samples/scripts/host, which draws them. A hand that is not there touches the buttons, and the nights between the days go by at once.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using EventSample;
using UnityEngine;
using PocketWasm;
using PocketWasm.Scripts;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        const double Day = 86400000;

        IEnumerator Events()
        {
            isHidden = true;
            // The places of the buttons, -1 for a touch on the event itself, -2 for a night, -3 for a night after which the player opens the game again.
            yield return Play("offer", "600 coins, 50 gem, 1 skin", -1, 0);
            yield return Play(
                "daily",
                "1600 coins, 5 gem, 10 gem, 50 gem",
                0,
                -3,
                0,
                -3,
                0,
                -3,
                0,
                -3,
                0,
                -3,
                0,
                -3,
                0
            );
            // The game draws the last of all shares.
            yield return Play("wheel", "1000 coins, 1 skin", 0, 0);
            yield return Play("questions", "1000 coins, 10 gem", 0, 2, 1, 0, 0);
            yield return Play("hunt", "1200 coins, 50 gem, 1 skin", 2, 0, 0, 0, -2, 1, 0, -2, 2, 0);
        }

        // DemoGame keeps to itself what only its own buttons use.
        static T Of<T>(DemoGame game, string name)
        {
            return (T)typeof(DemoGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
        }

        static void Set(DemoGame game, string name, object value)
        {
            typeof(DemoGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, value);
        }

        static DemoGame Open(string name)
        {
            var o = new GameObject(name);
            var game = o.AddComponent<DemoGame>();
            game.module = Resources.Load<WasmFile>("trial/" + name);
            game.about = Resources.Load<TextAsset>("trial/" + name + "-about");
            // Each event finds a new player.
            game.Save("demo.player", JsonUtility.ToJson(new Owned { coins = 1000 }));
            return game;
        }

        IEnumerator Play(string name, string want, params int[] touches)
        {
            DemoGame game = Open(name);
            yield return null;
            yield return null;
            var script = Of<JzScript>(game, "script");
            var host = Of<EventHost>(game, "host");
            if (script == null || host == null)
            {
                Wrong(name + " does not begin: " + Of<string>(game, "wrong"));
                Destroy(game.gameObject);
                yield break;
            }
            double from = (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0 - script.Time;
            script.Clock = () => from + script.Time;
            host.Draw = below => below - 1;
            int pictures = 0,
                windows = 0,
                last = Array.FindAll(touches, x => x >= 0).Length;
            foreach (int touch in touches)
            {
                if (touch == -1)
                {
                    yield return Shot(name + "-0");
                    script.Call("touched");
                    continue;
                }
                if (touch < -1)
                {
                    // By the hour, as no frame of a game is a day long.
                    yield return null;
                    for (int i = 0; i < 24; i++)
                        host.Advance(Day / 24);
                    if (touch == -3)
                        script.Call("start", JsonUtility.FromJson<About>(game.about.text).Start());
                    continue;
                }
                float stop = Time.realtimeSinceStartup + 10;
                while (Of<WindowContent>(game, "window") == null && Time.realtimeSinceStartup < stop)
                    yield return null;
                var window = Of<WindowContent>(game, "window");
                if (window == null)
                {
                    Wrong(
                        name
                            + ": there is no window "
                            + (windows + 1)
                            + ": "
                            + (Of<string>(game, "wrong") ?? "no error")
                    );
                    break;
                }
                if (!string.IsNullOrEmpty(window.picture))
                    pictures++;
                // The first days of a week look alike.
                if (++windows <= 3 || windows == last)
                    yield return Shot(name + "-" + windows);
                var answer = Of<Action<int>>(game, "answer");
                Set(game, "window", null);
                answer(touch);
            }
            for (int i = 0; i < 5; i++)
                yield return null;
            var owned = Of<Owned>(game, "owned");
            Same(
                name + ", " + windows + " windows, " + pictures + " with a picture",
                owned.coins + " coins" + (owned.bag.Length > 0 ? ", " : "") + string.Join(", ", owned.bag),
                want
            );
            if (pictures == 0)
                Wrong(name + " shows no picture");
            Destroy(game.gameObject);
            yield return null;
        }

        IEnumerator Shot(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            byte[] png = picture.EncodeToPNG();
            Destroy(picture);
            File.WriteAllBytes(At(name + ".png"), png);
            Say("picture " + name + ".png, " + png.Length / 1024 + " KB");
        }

        // ---- frames with an event open, and without

        IEnumerator Frames()
        {
            isHidden = true;
            DemoGame game = Open("offer");
            var before = gameObject.AddComponent<Before>();
            var after = gameObject.AddComponent<After>();
            after.First = before;
            yield return new WaitForSecondsRealtime(1);
            // Its windows are those of OnGUI, which makes garbage of its own; so only Update is counted, in which the event runs: its clock ticks each second.
            foreach (bool on in new[] { true, false, true, false })
            {
                game.enabled = on;
                yield return null;
                GC.Collect();
                yield return null;
                after.Begin();
                while (after.Count < After.All)
                    yield return null;
                Say((on ? "with an event" : "without") + ", " + After.All + " frames: " + after.Say());
            }
            Destroy(before);
            Destroy(after);
            Destroy(game.gameObject);
        }

        [DefaultExecutionOrder(-1000)]
        sealed class Before : MonoBehaviour
        {
            public long At,
                Bytes;

            void Update()
            {
                Bytes = GC.GetTotalMemory(false);
                At = Stopwatch.GetTimestamp();
            }
        }

        [DefaultExecutionOrder(1000)]
        sealed class After : MonoBehaviour
        {
            public const int All = 600;
            public Before First;
            public int Count = All;
            readonly double[] update = new double[All],
                frame = new double[All];
            long bytes;
            int collections;

            public void Begin()
            {
                bytes = 0;
                collections = GC.CollectionCount(0);
                Count = 0;
            }

            void Update()
            {
                if (Count >= All)
                    return;
                long now = Stopwatch.GetTimestamp();
                update[Count] = (now - First.At) * 1000.0 / Stopwatch.Frequency;
                bytes += Math.Max(0, GC.GetTotalMemory(false) - First.Bytes);
                frame[Count++] = Time.unscaledDeltaTime * 1000.0;
            }

            public string Say()
            {
                Array.Sort(update);
                Array.Sort(frame);
                return "Update, ms: median "
                    + update[All / 2].ToString("F3")
                    + ", 95 of 100 below "
                    + update[All * 95 / 100].ToString("F3")
                    + ", longest "
                    + update[All - 1].ToString("F3")
                    + "; frame, ms: median "
                    + frame[All / 2].ToString("F1")
                    + ", longest "
                    + frame[All - 1].ToString("F1")
                    + "; garbage in Update "
                    + bytes / All
                    + " bytes a frame, "
                    + (GC.CollectionCount(0) - collections)
                    + " collections";
            }
        }
    }
}
#endif
