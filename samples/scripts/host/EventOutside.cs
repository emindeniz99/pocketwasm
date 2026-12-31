// Version 3 of what a game offers to events: what leaves the game. tools/scripts/docs/building-blocks.md, group 7. Every line is an interface of its own, and has() says no to those that a game does not have.
using System;
using System.Collections.Generic;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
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
        /// <summary>This is a good moment to ask for a rating, and it comes once in 60 days for a player, whatever events there are. A phone shows that window a few times a year at most.</summary>
        void AskForRating();
    }

    public interface IEventVibration
    {
        /// <summary>light: a tenth of a second at most, strong: half a second. The player's own setting comes first: do nothing when vibration is off in your game or on the phone.</summary>
        void Vibrate(bool isStrong);
    }

    public sealed partial class EventHost
    {
        partial void AddOutside(Dictionary<string, Func<object[], object>> all)
        {
            if (game is IEventReminders)
                all["remind"] = a => Remind((string)a[0], (string)a[1], (double)a[2]);
            if (game is IEventAds ads)
                all["showAd"] = a =>
                {
                    // One ad for one touch, so none begins by itself.
                    if (passed < player.AdUntil || !IsTouched() || !IsCounted(player.Ads, rules.AdsInDay, 1))
                    {
                        Later(a[1], "none");
                        return null;
                    }
                    player.AdUntil = passed + rules.SecondsForAd * 1000.0;
                    Action<string> got = Once<string>(rules.SecondsForAd, r =>
                        Later(a[1], r == "watched" || r == "closed" ? r : "none")
                    );
                    try
                    {
                        ads.ShowAd((string)a[0], r =>
                        {
                            // Also when the event has ended meanwhile: those of others may show one again.
                            player.AdUntil = 0;
                            got(r);
                        });
                    }
                    catch
                    {
                        player.AdUntil = 0;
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
                    if (!IsTouched() || !IsCounted(player.Shares, rules.SharesInDay, 1))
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
                    // Not for a touch: a phone may show nothing then, and Apple does not want it behind a button.
                    const string key = "_/rated";
                    double day = Today();
                    if (IsResting || passed < rules.MinutesToRating * 60000.0)
                        return null;
                    if (double.TryParse(game.Load(key), out double last) && Math.Abs(day - last) < rules.DaysToRating)
                        return null;
                    game.Save(key, day + "");
                    rating.AskForRating();
                    return null;
                };
            if (game is IEventVibration vibration)
                all["vibrate"] = a =>
                {
                    var how = (string)a[0];
                    if (how != "light" && how != "strong")
                        throw new ArgumentException("light or strong, and not " + how);
                    int most = rules.SecondsOfVibration * 10,
                        tenths = how == "strong" ? 5 : 1;
                    if (player.Shaken?.Length != most)
                    {
                        player.Shaken = new double[most];
                        for (int i = 0; i < most; i++)
                            player.Shaken[i] = -10000;
                        player.Next = 0;
                    }
                    // The oldest ones have to be ten seconds old. More are dropped without an error.
                    if (tenths > most || player.Shaken[(player.Next + tenths - 1) % most] > passed - 10000)
                        return null;
                    for (; tenths > 0; tenths--)
                    {
                        player.Shaken[player.Next] = passed;
                        player.Next = (player.Next + 1) % most;
                    }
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

        // What waits on the phone stands in a line of "event id time", because the phone does not say what it has.
        object Remind(string id, string text, double seconds)
        {
            var reminders = (IEventReminders)game;
            double now = Milliseconds() / 1000;
            const string key = "_/reminders";
            string[] old = (game.Load(key) ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string kept = "";
            int own = 0,
                all = 0;
            for (int i = 0; i + 2 < old.Length; i += 3)
                if ((old[i] != name || old[i + 1] != id) && double.TryParse(old[i + 2], out double due) && due > now)
                {
                    kept += old[i] + " " + old[i + 1] + " " + old[i + 2] + " ";
                    all++;
                    if (old[i] == name)
                        own++;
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
                if (own >= rules.Reminders)
                    throw new InvalidOperationException("an event has " + rules.Reminders + " reminders at most");
                Room(1, kept.Length + 140);
                // Those of other events are no fault of this one: it hears the same as when the player allows none.
                good = all < rules.RemindersTogether && reminders.Remind(name, id, text, seconds);
                if (good)
                    kept += name + " " + id + " " + Math.Floor(now + seconds);
            }
            SaveAs(key, kept);
            return good;
        }
    }
}
