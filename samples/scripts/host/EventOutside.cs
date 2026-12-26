// Version 3 of what a game offers to events: what leaves the game. tools/scripts/docs/building-blocks.md, group 7. Every line is an interface of its own, and has() says no to those that a game does not have.
using System;
using System.Collections.Generic;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    public interface IEventReminders
    {
        /// <summary>A message on the phone later, in the place of the one with the same id. False: the player does not allow messages. Ask for that at a good moment of your own, for a phone lets a game ask once.
        /// Move one that would come at night to the morning: the host knows no clock of the player.</summary>
        bool Remind(string eventName, string id, string text, double seconds);

        /// <summary>Takes it back.</summary>
        void Forget(string eventName, string id);
    }

    public interface IEventAds
    {
        /// <summary>Shows an ad to its end, which the player has just asked for. The answer: watched, closed, or none when there is no ad. place: a name for your ad service.</summary>
        void ShowAd(string place, Action<string> answer);
    }

    public interface IEventSharing
    {
        /// <summary>Opens the phone's own window for sharing. picture: one that is loaded, or null. The answer is false when the player closed it, where the phone says so.</summary>
        void Share(string text, string picture, Action<bool> answer);
    }

    public interface IEventRating
    {
        /// <summary>This is a good moment to ask for a rating. The game decides whether it asks: a phone shows that window a few times a year at most.</summary>
        void AskForRating();
    }

    public interface IEventVibration
    {
        void Vibrate(bool isStrong);
    }

    public sealed partial class EventHost
    {
        double touchedUntil = -1;
        bool isAdOpen,
            hasAsked;
        int vibrations,
            shakes;

        void AddOutside(Dictionary<string, Func<object[], object>> all)
        {
            if (game is IEventReminders)
                all["remind"] = a => Remind((string)a[0], (string)a[1], (double)a[2]);
            if (game is IEventAds ads)
                all["showAd"] = a =>
                {
                    // One ad for one touch, so none begins by itself.
                    if (isAdOpen || !IsTouched() || !IsCounted(shown, rules.AdsInDay, 1))
                    {
                        Later(a[1], "none");
                        return null;
                    }
                    isAdOpen = true;
                    Action<string> got = Once<string>(rules.SecondsForAd, r =>
                    {
                        isAdOpen = false;
                        Later(a[1], r == "watched" || r == "closed" ? r : "none");
                    });
                    try
                    {
                        ads.ShowAd((string)a[0], got);
                    }
                    catch
                    {
                        isAdOpen = false;
                        throw;
                    }
                    return null;
                };
            if (game is IEventSharing sharing)
                all["share"] = a =>
                {
                    var picture = (string)a[1];
                    if (picture != null && !Has(picture))
                        throw new ArgumentException("load the picture first: " + picture);
                    if (!IsTouched())
                    {
                        Later(a[2], false);
                        return null;
                    }
                    Action<string> got = Once<string>(rules.SecondsForAd, r => Later(a[2], r != null));
                    sharing.Share((string)a[0], picture, good => got(good ? "shared" : null));
                    return null;
                };
            if (game is IEventRating rating)
                all["askForRating"] = a =>
                {
                    // After something that the player did, and never as the first thing of an event.
                    if (hasAsked || IsResting || !IsTouched())
                        return null;
                    hasAsked = true;
                    rating.AskForRating();
                    return null;
                };
            if (game is IEventVibration vibration)
                all["vibrate"] = a =>
                {
                    var how = (string)a[0];
                    if (how != "light" && how != "strong")
                        throw new ArgumentException("light or strong, and not " + how);
                    // A few until the player touches the event again, so that no event shakes the phone for hours.
                    if (vibrations++ < rules.VibrationsInSecond && shakes++ < rules.VibrationsForTouch)
                        vibration.Vibrate(how == "strong");
                    return null;
                };
        }

        // Whether the player touched something of the event a moment ago, for which nothing was opened yet.
        bool IsTouched()
        {
            bool r = passed <= touchedUntil;
            touchedUntil = -1;
            return r;
        }

        // What waits on the phone stands in a line of "id time", because the phone does not say what it has.
        object Remind(string id, string text, double seconds)
        {
            var reminders = (IEventReminders)game;
            double now = Milliseconds() / 1000;
            string[] old = (game.Load(name + "/reminders") ?? "").Split(
                new[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries
            );
            string kept = "";
            int count = 0;
            for (int i = 0; i + 1 < old.Length; i += 2)
                if (old[i] != id && double.TryParse(old[i + 1], out double due) && due > now)
                {
                    kept += old[i] + " " + old[i + 1] + " ";
                    count++;
                }
            bool good = false;
            if (text == "")
                reminders.Forget(name, id);
            else
            {
                if (text.Length > rules.LettersInReminder)
                    throw new ArgumentException("a reminder has " + rules.LettersInReminder + " letters at most");
                if (!(seconds >= 60 && seconds <= rules.DaysToReminder * 86400.0))
                    throw new ArgumentException(
                        "a reminder comes after 60 seconds or more, and " + rules.DaysToReminder + " days at most"
                    );
                if (count >= rules.Reminders)
                    throw new InvalidOperationException("an event has " + rules.Reminders + " reminders at most");
                Room(1, kept.Length + 80);
                good = reminders.Remind(name, id, text, seconds);
                if (good)
                    kept += id + " " + Math.Floor(now + seconds);
            }
            Save("/reminders", kept);
            return good;
        }
    }
}
