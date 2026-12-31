// NAME.json: the order of the team to the game, with the signature of the team. It knows nothing of Unity. The way of it: tools/scripts/docs/programmer.md.
using System;
using System.Collections.Generic;
using PocketWasm;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>What NAME.json says. start: what the function start gets, as text, and startIs what it is: json, string, number, boolean, or nothing.</summary>
    [Serializable]
    public sealed class About
    {
        public string name = "",
            game = "",
            channel = "",
            begins = "",
            ends = "",
            start = "",
            startIs = "";
        public int version;

        /// <summary>Grows with each order for this name, also with one that goes back to an older version.</summary>
        public int serial;
        public ModuleFile module = new ModuleFile();
        public string[] functions = new string[0],
            optional = new string[0];

        /// <summary>The most that the event may give at a time, and how often in a day. They only make the table of the game smaller. Nothing here and -1: as the table says.</summary>
        public Item[] gifts = new Item[0];
        public int giftsInDay = -1;

        /// <summary>Milliseconds since 1970 at which it ends.</summary>
        public double Until
        {
            get { return string.IsNullOrEmpty(ends) ? double.MaxValue : Moment(ends); }
        }

        /// <summary>Whether it has begun and not ended.</summary>
        public bool IsOn(double now)
        {
            return now < Until && (string.IsNullOrEmpty(begins) || now >= Moment(begins));
        }

        static double Moment(string text)
        {
            DateTime at = DateTime.Parse(
                text,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal
                    | System.Globalization.DateTimeStyles.AssumeUniversal
            );
            return (at.Ticks - 621355968000000000) / 10000.0;
        }

        public object[] Start()
        {
            return string.IsNullOrEmpty(startIs)
                ? new object[0]
                : new object[]
                {
                    startIs == "number" ? double.Parse(start, System.Globalization.CultureInfo.InvariantCulture)
                    : startIs == "boolean" ? start == "true"
                    : (object)start,
                };
        }

        /// <summary>The rules of the game, with the functions and the gifts of this event.</summary>
        public EventRules Rules()
        {
            var rules = new EventRules { May = functions, Optional = optional };
            if (giftsInDay >= 0)
                rules.RewardsInDay = Math.Min(rules.RewardsInDay, giftsInDay);
            if (gifts == null || gifts.Length == 0)
                return rules;
            var most = new Dictionary<string, int>();
            foreach (Item one in gifts)
                if (one?.kind != null && rules.MostOfKind.TryGetValue(one.kind, out int all))
                    most[one.kind] = Math.Min(all, one.count);
            rules.MostOfKind = most;
            return rules;
        }

        /// <summary>For the class Loader: only the file that this order names, whatever a server or the device has.</summary>
        public bool Takes(string name, int version, byte[] file)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant()
                    == module.sha256;
        }
    }

    /// <summary>The module beside NAME.json. sha256: that of the file, in small letters.</summary>
    [Serializable]
    public sealed class ModuleFile
    {
        public string file = "",
            sha256 = "";
    }

    public static class EventOrder
    {
        /// <summary>Whether the owner of the key signed this file. publicKey: the 32 bytes that <c>tools/sign.mjs new-key</c> prints.
        /// The signature is the last field, always in this form, and it is for each byte in front of it. So nothing has to be read or written again to check it.</summary>
        public static bool IsSigned(byte[] file, byte[] publicKey)
        {
#if WASM_SIGNATURES
            const string before = ",\n  \"signature\": \"",
                behind = "\"\n}\n";
            const int letters = 88;
            int length = file.Length - before.Length - letters - behind.Length;
            // A module begins with another byte, so a signature of one is none of the other.
            if (length < 1 || file[0] != '{')
                return false;
            string end = System.Text.Encoding.ASCII.GetString(file, length, file.Length - length);
            if (!end.StartsWith(before, StringComparison.Ordinal) || !end.EndsWith(behind, StringComparison.Ordinal))
                return false;
            try
            {
                string text = end.Substring(before.Length, letters);
                byte[] signature = Convert.FromBase64String(text);
                // Some bits of the last letter count for nothing: only one of these texts is right.
                return Convert.ToBase64String(signature) == text && Ed25519.Check(publicKey, signature, file, length);
            }
            catch (FormatException)
            {
                return false;
            }
#else
            throw new InvalidOperationException("a key needs the tick Signed modules (WASM_SIGNATURES)");
#endif
        }

        /// <summary>Why a game does not follow an order that is signed well, or null. last: the highest serial that this phone has followed for this name.</summary>
        public static string Refusal(About about, string game, string channel, int last)
        {
            return about.game != game ? "it is for the game " + about.game
                : about.channel != channel ? "it is for the channel " + about.channel
                : about.serial < 1 ? "it has no serial number"
                : about.serial < last ? "its serial number is " + about.serial + ", and this phone has followed " + last
                : null;
        }
    }
}
