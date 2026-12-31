#if WASM_GUESTS
using System;
using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>
    /// What a plugin or a script may ask of the phone, as "phone". It is yours: take out what your game does not want, and add what your own packages can do, such as a window for sharing.
    /// No server can bring a function of C# to an app that people have already, so think of them before the release.
    /// </summary>
    [Guest("phone")]
    public sealed partial class Phone
    {
        /// <summary>The language of the phone, as Unity names it: "Turkish".</summary>
        public string Language => Application.systemLanguage.ToString();

        /// <summary>0 to 1, and -1 where the device does not say.</summary>
        public double Battery => SystemInfo.batteryLevel;

        /// <summary>"none", "mobile" or "wifi". That a server answers it does not say.</summary>
        public string Network =>
            Application.internetReachability == NetworkReachability.NotReachable ? "none"
            : Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork ? "mobile"
            : "wifi";

        /// <summary>So many minutes the player's clock is ahead of UTC at this moment, in milliseconds since 1970: -240 in New York in July, and -300 in December. <c>Date</c> of a script is UTC on each device.</summary>
        public int MinutesFromUtc(double at) =>
            (int)
                TimeZoneInfo
                    .Local.GetUtcOffset(new DateTime(621355968000000000 + (long)(at * 10000), DateTimeKind.Utc))
                    .TotalMinutes;

        /// <summary>Opens the browser. Only https, for other addresses start other apps.</summary>
        public void Open(string address)
        {
            if (address == null || !address.StartsWith("https://", StringComparison.Ordinal))
                throw new ArgumentException("an address with https://");
            Application.OpenURL(address);
        }

        /// <summary>Puts a text where the player can paste it, such as a code for a friend.</summary>
        public void Copy(string text)
        {
            GUIUtility.systemCopyBuffer = text;
        }

        /// <summary>One strength and one length, which is all that Unity has. Because of this line Unity gives an Android app the permission VIBRATE, and no player is asked for it.</summary>
        public void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
#endif
