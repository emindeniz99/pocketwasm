// The network of WasiHttp.cs in a game of Unity: UnityWebRequest. Tried on an iPad and a Moto, see docs/research/2026-12-26-phones.md.
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace PocketWasm
{
    /// <summary>Sends requests and calls <see cref="WasiHttp.Update"/> in each frame. Unity keeps the cookies of all requests of the game together, so this forgets those for the URL of a request before and after it. The game's own cookies for that URL go too; those for other servers stay.</summary>
    [AddComponentMenu("")] // code makes it, and nobody puts it on an object by hand
    public sealed class UnityHttp : MonoBehaviour
    {
        /// <summary>The network for one program.</summary>
        public WasiHttp Http { get; private set; }

        /// <summary>Adds what the program must not see, such as a key, to each request before it goes out.</summary>
        public Action<WasiRequest, UnityWebRequest> Before;

        /// <summary>Whether cookies stay as they are. Then a program sends those of the game and of other programs to the servers that it may ask.</summary>
        public bool KeepsCookies;

        /// <summary>Makes the network for one program. It ends with <paramref name="on"/>.</summary>
        public static UnityHttp Make(GameObject on, HttpRules rules)
        {
            var r = on.AddComponent<UnityHttp>();
            r.Http = new WasiHttp(rules, r.Send) { Refused = r.Say };
            return r;
        }

        // For the answers that a program takes as they come: a look at each of them, in each frame.
        Action looks;

        // Those of this frame, where a long one counts as one for each 200 letters, and how many had no room.
        int lines,
            more;

        // A plugin can be refused some thousand times in a frame, and Unity writes each line with its stack into a file.
        void Say(string why)
        {
            if (lines < 100)
                Debug.LogWarning("a plugin may not send this: " + why);
            else
                more++;
            lines += 1 + why.Length / 200;
        }

        void OnDestroy()
        {
            Http?.Clear();
        }

        void Update()
        {
            looks?.Invoke();
            Http?.Update();
            if (more > 0)
                Debug.LogWarning("and " + more + " more that a plugin may not send, in one frame");
            lines = more = 0;
        }

        // With a callback and not as a coroutine: that would keep 23 KB of .NET with the stripping level Minimal, and end with this object.
        /// <summary>Sends one request of the game in the same way, without the rules: with <see cref="Before"/>, without cookies and without following a redirect. <paramref name="answer"/> gets what came, some frames later, or at once when Unity refuses the request.</summary>
        public void Send(WasiRequest q, Action<WasiResponse> answer)
        {
            UnityWebRequest ask = null;
            UnityWebRequestAsyncOperation sent = null;
            var got = new WasmBehaviour.Receiver { Most = q.MaxBytes };
            // Unity refuses more than the standard does, such as a header with a parenthesis that does not close. That may not come out of the call of a module.
            string at = "the address";
            try
            {
                ask = new UnityWebRequest(q.Url, q.Method);
                ask.downloadHandler = got;
                // Unity counts the whole answer. One in pieces may take longer, and WasiHttp ends it when nothing comes.
                ask.timeout = q.Part != null ? 0 : Math.Max(1, (int)Math.Ceiling(q.Seconds));
                // The program sees that it has to go elsewhere, and asks again. Then the rules look at the new server.
                ask.redirectLimit = 0;
                if (q.Body != null)
                    ask.uploadHandler = new UploadHandlerRaw(q.Body);
                Forget(q);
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
                sent = ask.SendWebRequest();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Unity does not send a request of a plugin, for " + at + ": " + e.Message);
            }
            if (sent == null)
            {
                ask?.Dispose();
                answer(new WasiResponse { Error = HttpError.ProtocolError });
                return;
            }
            q.Stop = ask.Abort;
            int seen = 0;
            Action look = null;
            if (q.Part != null)
                looks += look = () =>
                {
                    if (got.IsFull)
                        return;
                    // Unity reads the head on another thread, so its last lines may come after the status. A frame later, or with the body, all are there.
                    if (seen < 2 && ask.responseCode > 0 && (++seen == 2 || !got.IsEmpty))
                    {
                        seen = 2;
                        // The cookies of the answer came with its head.
                        Forget(q);
                        q.Part(Head(ask));
                    }
                    if (seen == 2 && !got.IsEmpty)
                        q.Part(new WasiResponse { Body = got.Take() });
                };
            sent.completed += done =>
            {
                q.Stop = null;
                Forget(q);
                look?.Invoke();
                looks -= look;
                // With the head once more, which nobody reads then.
                WasiResponse a = Came(ask, got);
                ask.Dispose();
                answer(a);
            };
        }

        static WasiResponse Came(UnityWebRequest ask, WasmBehaviour.Receiver got)
        {
            // Unity's documentation says of redirectLimit 0 that a redirect ends "with a system error". It does not say which result and
            // responseCode that gives, and it was not tried on each platform. So a code of a redirect is an answer, whatever the result is.
            int code = (int)ask.responseCode;
            bool elsewhere = code == 301 || code == 302 || code == 303 || code == 307 || code == 308;
            bool answered =
                ask.result == UnityWebRequest.Result.Success || ask.result == UnityWebRequest.Result.ProtocolError;
            if (got.IsFull)
                return new WasiResponse { Error = HttpError.AnswerTooLong };
            if (code <= 0 || !answered && !elsewhere)
                return new WasiResponse { Error = code > 0 ? HttpError.Terminated : HttpError.Unavailable };
            WasiResponse r = Head(ask);
            r.Body = got.data;
            return r;
        }

        static WasiResponse Head(UnityWebRequest ask)
        {
            var headers = new List<string>();
            foreach (KeyValuePair<string, string> one in ask.GetResponseHeaders() ?? new Dictionary<string, string>())
            {
                // Letters outside of ASCII come back as other ones on Android, and end the request on iOS.
                if (!IsPlain(one.Value))
                    continue;
                headers.Add(one.Key);
                headers.Add(one.Value);
            }
            return new WasiResponse { Status = (int)ask.responseCode, Headers = headers.ToArray() };
        }

        // In a browser this does nothing, for there the cookies are the browser's.
        void Forget(WasiRequest q)
        {
            if (!KeepsCookies)
                UnityWebRequest.ClearCookieCache(new Uri(q.Url));
        }

        static bool IsPlain(string s)
        {
            foreach (char c in s)
                if (c > 126)
                    return false;
            return true;
        }
    }
}
#endif
