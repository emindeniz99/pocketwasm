// Version 3 of what a game offers to events: things in the scene. tools/scripts/docs/building-blocks.md, group 8. UnityStage.cs is one for Unity.
using System;
using System.Collections.Generic;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>thing: an object that stands for this thing alone, also when another event has one with the same id. The game ignores one that it does not know.</summary>
    public interface IEventStage
    {
        /// <summary>Puts an asset of the game to a place that has this name in the scene. The answer is false when there is no such asset or place. touched: call it when the player touches the thing.</summary>
        void Put(object thing, string asset, string place, Action touched, Action<bool> answer);

        /// <summary>seconds: from 0, at once, to a minute.</summary>
        void Move(object thing, string place, double seconds);

        /// <summary>Plays an animation of the asset. One that it does not have is no error.</summary>
        void Play(object thing, string animation);

        /// <summary>It also comes at the end of the event, for each thing that is there.</summary>
        void TakeAway(object thing);
    }

    public sealed partial class EventHost
    {
        sealed class Thing
        {
            public bool IsThere;
        }

        readonly Dictionary<string, Thing> things = new Dictionary<string, Thing>();
        int staged;

        void AddStage(Dictionary<string, Func<object[], object>> all)
        {
            if (!(game is IEventStage stage))
                return;
            all["put"] = a =>
            {
                Staged();
                var id = (string)a[0];
                if (id == "close")
                    throw new ArgumentException(Taken(id));
                // Another thing with this id goes.
                TakeAway(stage, id);
                if (things.Count >= rules.Things)
                    throw new InvalidOperationException(
                        "an event has " + rules.Things + " things in the scene at most"
                    );
                var thing = new Thing();
                things[id] = thing;
                bool open = true;
                stage.Put(
                    thing,
                    (string)a[1],
                    (string)a[2],
                    () => Touched(id, thing),
                    good =>
                    {
                        if (!open)
                            return;
                        open = false;
                        // It was taken away while it was loading, or the event is over.
                        bool isWanted = Is(id, thing);
                        if (good && !isWanted)
                            stage.TakeAway(thing);
                        else if (!good && isWanted)
                            things.Remove(id);
                        thing.IsThere = good && isWanted;
                        Later(a[3], thing.IsThere);
                    }
                );
                return null;
            };
            all["move"] = a =>
            {
                stage.Move(There(a[0]), (string)a[1], Math.Min(Seconds((double)a[2]), 60));
                return null;
            };
            all["play"] = a =>
            {
                stage.Play(There(a[0]), (string)a[1]);
                return null;
            };
            all["takeAway"] = a =>
            {
                TakeAway(stage, (string)a[0]);
                return null;
            };
        }

        void Staged()
        {
            if (staged++ >= rules.StageChangesInFrame)
                throw new InvalidOperationException(
                    "an event changes the scene " + rules.StageChangesInFrame + " times in a frame at most"
                );
        }

        Thing There(object id)
        {
            Staged();
            return things.TryGetValue((string)id, out Thing thing) && thing.IsThere
                ? thing
                : throw new ArgumentException("there is no thing " + id + ": wait for put");
        }

        bool Is(string id, Thing thing)
        {
            return things.TryGetValue(id, out Thing now) && now == thing;
        }

        void TakeAway(IEventStage stage, string id)
        {
            if (!things.TryGetValue(id, out Thing thing))
                return;
            things.Remove(id);
            thing.IsThere = false;
            stage.TakeAway(thing);
        }

        void ClearStage()
        {
            foreach (KeyValuePair<string, Thing> one in things)
                ((IEventStage)game).TakeAway(one.Value);
            things.Clear();
        }

        // As a touch on a button without a price.
        void Touched(string id, Thing thing)
        {
            if (script == null || !thing.IsThere || isPressed || touches >= rules.TouchesWaiting)
                return;
            Touch();
            var answer = new Answer
            {
                Function = "used",
                Value = new object[] { id, "" },
                Price = 0,
                Still = () => thing.IsThere,
                Then = () =>
                {
                    touches--;
                    isPressed = false;
                },
            };
            isPressed = Call(answer, ref touches);
        }
    }
}
