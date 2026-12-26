// The network of WasiHttp.cs in a game of Unity: UnityWebRequest. Tried on an iPad and a Moto, see docs/research/2026-12-26-phones.md.
#if UNITY_2021_3_OR_NEWER && WASM_COMPONENTS && !WASM_NO_SERVICES
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Components
{
    /// <summary>Sends requests and calls <see cref="WasiHttp.Update"/> in each frame. Unity keeps the cookies of all requests of the game together, so this forgets those for the URL of a request before and after it. The game's own cookies for that URL go too; those for other servers stay.</summary>
    public sealed class UnityHttp : MonoBehaviour
    {
        /// <summary>The network for one program.</summary>
        public WasiHttp Http { get; private set; }

        /// <summary>Adds what the program must not see, such as a key, to each request before it goes out.</summary>
        public Action<HttpRequest, UnityWebRequest> Before;

        /// <summary>Whether cookies stay as they are. Then a program sends those of the game and of other programs to the servers that it may ask.</summary>
        public bool KeepsCookies;

        /// <summary>Makes the network for one program. It ends with <paramref name="on"/>.</summary>
        public static UnityHttp Make(GameObject on, HttpRules rules)
        {
            var r = on.AddComponent<UnityHttp>();
            r.Http = new WasiHttp(rules, (q, answer) => r.StartCoroutine(r.Ask(q, answer)))
            {
                Refused = why => Debug.LogWarning("a plugin may not send this: " + why),
            };
            return r;
        }

        void Update()
        {
            Http?.Update();
        }

        // Not private, for unity/Trial.
        internal IEnumerator Ask(HttpRequest q, Action<HttpAnswer> answer)
        {
            using (var ask = new UnityWebRequest(q.Url, q.Method))
            {
                var got = new Few(q.MostBytes);
                ask.downloadHandler = got;
                ask.timeout = Math.Max(1, (int)Math.Ceiling(q.Seconds));
                // The program sees that it has to go elsewhere, and asks again. Then the rules look at the new server.
                ask.redirectLimit = 0;
                if (q.Body != null)
                    ask.uploadHandler = new UploadHandlerRaw(q.Body);
                Forget(q);
                UnityWebRequestAsyncOperation sent = Send(q, ask);
                if (sent == null)
                {
                    answer(new HttpAnswer { Error = HttpError.ProtocolError });
                    yield break;
                }
                yield return sent;
                Forget(q);
                // Unity's documentation says of redirectLimit 0 that a redirect ends "with a system error". It does not say which result and
                // responseCode that gives, and it was not tried on each platform. So a code of a redirect is an answer, whatever the result is.
                int code = (int)ask.responseCode;
                bool elsewhere = code == 301 || code == 302 || code == 303 || code == 307 || code == 308;
                bool answered =
                    ask.result == UnityWebRequest.Result.Success || ask.result == UnityWebRequest.Result.ProtocolError;
                if (got.TooLong)
                    answer(new HttpAnswer { Error = HttpError.AnswerTooLong });
                else if (code <= 0 || !answered && !elsewhere)
                    answer(new HttpAnswer { Error = HttpError.Unavailable });
                else
                {
                    var headers = new List<string>();
                    foreach (
                        KeyValuePair<string, string> one in ask.GetResponseHeaders() ?? new Dictionary<string, string>()
                    )
                    {
                        // Letters outside of ASCII come back as other ones on Android, and end the request on iOS.
                        if (!IsPlain(one.Value))
                            continue;
                        headers.Add(one.Key);
                        headers.Add(one.Value);
                    }
                    answer(
                        new HttpAnswer
                        {
                            Status = code,
                            Headers = headers.ToArray(),
                            Body = got.Bytes,
                        }
                    );
                }
            }
        }

        // In a browser this does nothing, for there the cookies are the browser's.
        void Forget(HttpRequest q)
        {
            if (!KeepsCookies)
                UnityWebRequest.ClearCookieCache(new Uri(q.Url));
        }

        // Null when Unity refuses it. It throws for headers that the standard allows, such as a parenthesis that does not close, and an exception in the
        // coroutine would leave the program without an answer.
        UnityWebRequestAsyncOperation Send(HttpRequest q, UnityWebRequest ask)
        {
            string at = "";
            try
            {
                for (int i = 0; i < q.Headers.Length; i += 2)
                {
                    // An iPad sends a header without a value and Android does not. So nobody does.
                    if (q.Headers[i + 1].Length == 0)
                        continue;
                    at = "the header " + q.Headers[i];
                    ask.SetRequestHeader(q.Headers[i], q.Headers[i + 1]);
                }
                at = "Before";
                Before?.Invoke(q, ask);
                at = "the request";
                return ask.SendWebRequest();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Unity does not send a request of a plugin, for " + at + ": " + e.Message);
                return null;
            }
        }

        static bool IsPlain(string s)
        {
            foreach (char c in s)
                if (c > 126)
                    return false;
            return true;
        }

        // Stops where the answer is longer than allowed, and does not load the rest.
        sealed class Few : DownloadHandlerScript
        {
            readonly int most;
            readonly MemoryStream all = new MemoryStream();
            public bool TooLong;

            public Few(int most)
                : base(new byte[16384])
            {
                this.most = most;
            }

            public byte[] Bytes
            {
                get { return all.ToArray(); }
            }

            protected override bool ReceiveData(byte[] data, int length)
            {
                TooLong |= all.Length + length > most;
                if (!TooLong)
                    all.Write(data, 0, length);
                return !TooLong;
            }
        }
    }
}
#endif
