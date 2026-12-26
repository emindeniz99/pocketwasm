// The network of WasiHttp.cs in a game of Unity: UnityWebRequest. It has not run on a device yet; it compiles with Unity's assemblies.
#if UNITY_2021_3_OR_NEWER && WASM_COMPONENTS && !WASM_NO_SERVICES
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmCore.Components
{
    /// <summary>Sends requests and calls <see cref="WasiHttp.Update"/> in each frame. Unity keeps the cookies of all requests of the game together: use a server for plugins that sets none.</summary>
    public sealed class UnityHttp : MonoBehaviour
    {
        /// <summary>The network for one program.</summary>
        public WasiHttp Http { get; private set; }

        /// <summary>Adds what the program must not see, such as a key, to each request before it goes out.</summary>
        public Action<HttpRequest, UnityWebRequest> Before;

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

        IEnumerator Ask(HttpRequest q, Action<HttpAnswer> answer)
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
                for (int i = 0; i < q.Headers.Length; i += 2)
                    ask.SetRequestHeader(q.Headers[i], q.Headers[i + 1]);
                Before?.Invoke(q, ask);
                yield return ask.SendWebRequest();
                if (got.TooLong)
                    answer(new HttpAnswer { Error = HttpError.AnswerTooLong });
                else if (ask.result == UnityWebRequest.Result.ConnectionError || ask.responseCode == 0)
                    answer(new HttpAnswer { Error = HttpError.Unavailable });
                else
                {
                    var headers = new List<string>();
                    foreach (
                        KeyValuePair<string, string> one in ask.GetResponseHeaders() ?? new Dictionary<string, string>()
                    )
                    {
                        headers.Add(one.Key);
                        headers.Add(one.Value);
                    }
                    answer(
                        new HttpAnswer
                        {
                            Status = (int)ask.responseCode,
                            Headers = headers.ToArray(),
                            Body = got.Bytes,
                        }
                    );
                }
            }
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
