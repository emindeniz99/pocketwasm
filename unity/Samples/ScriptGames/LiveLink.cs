using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PocketWasm.Samples.Games
{
    /// <summary>
    /// Takes scripts from tools/live of the repository, which runs on your computer: save a file there, and the game that plays here has it. Also tells the terminal what the game prints and what went wrong.
    /// Add it beside Script Games. It works in the editor and in development builds. In a release it is empty.
    /// The game asks, and nobody can reach it from outside. It takes a command only when the answer has a sum that nobody makes without the code, over a number that the game has just thought of. The code itself never leaves the device.
    /// </summary>
    public sealed class LiveLink : MonoBehaviour
    {
        [Tooltip("Where tools/live runs, such as http://192.168.1.20:8123. It prints the address")]
        public string Address = "http://127.0.0.1:8123";

        [Tooltip(
            "The code that tools/live prints. Empty in the editor: that of this computer. A build for players does not get it"
        )]
        public string Code = "";

#if (UNITY_EDITOR || DEVELOPMENT_BUILD) && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        [Serializable]
        sealed class Line
        {
            public string kind,
                text;
        }

        [Serializable]
        sealed class Report
        {
            public Line[] lines;
            public ScriptGames.Answer[] answers;
        }

        const int MostLines = 200; // that wait for the network
        ScriptGames game;
        string path; // with a name for this run of the game
        readonly List<Line> lines = new List<Line>();
        readonly List<ScriptGames.Answer> answers = new List<ScriptGames.Answer>();
        bool isKnown,
            hasWarned;

        IEnumerator Start()
        {
            game = GetComponent<ScriptGames>();
#if UNITY_EDITOR
            // Where tools/live keeps it.
            string file = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".pocketwasm-live"
            );
            if (Code.Length == 0 && System.IO.File.Exists(file))
                Code = System.IO.File.ReadAllText(file).Trim();
#endif
            if (game == null || Code.Length < 12)
            {
                Debug.LogWarning(
                    game == null
                        ? "Live Link stands beside Script Games, and there is none"
                        : "Live Link has no code: node tools/live/live.mjs serve FILE prints one",
                    this
                );
                yield break;
            }
            game.Said += (kind, text) =>
            {
                if (lines.Count < MostLines)
                    lines.Add(new Line { kind = kind, text = text });
            };
            path =
                "?game="
                + Uri.EscapeDataString(Application.platform + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            StartCoroutine(Tell());
            for (; ; )
            {
                // The server keeps the question until there is a command, ten seconds at most.
                string[] got = new string[1];
                yield return Ask("/next" + path, null, got);
                if (got[0] == null)
                {
                    yield return new WaitForSecondsRealtime(2);
                    continue;
                }
                if (got[0].Length == 0)
                    continue;
                ScriptGames.Answer answer;
                try
                {
                    answer = game.Do(JsonUtility.FromJson<ScriptGames.Command>(got[0]));
                }
                catch (ArgumentException e)
                {
                    answer = new ScriptGames.Answer { text = "not a command: " + e.Message };
                }
                answers.Add(answer);
            }
        }

        IEnumerator Tell()
        {
            for (; ; )
            {
                yield return null;
                if (!isKnown || lines.Count + answers.Count == 0)
                    continue;
                string body = JsonUtility.ToJson(new Report { lines = lines.ToArray(), answers = answers.ToArray() });
                lines.Clear();
                answers.Clear();
                yield return Ask("/said" + path, body, new string[1]);
            }
        }

        // got: the answer, "" for none, or null when nobody was there or the sum was wrong.
        IEnumerator Ask(string where, string body, string[] got)
        {
            string number = Guid.NewGuid().ToString("N");
            UnityWebRequest q;
            UnityWebRequestAsyncOperation sent = null;
            q = new UnityWebRequest(Address.TrimEnd('/') + where, body == null ? "GET" : "POST")
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 20,
            };
            using (q)
            {
                if (body != null)
                    q.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                q.SetRequestHeader("X-Live-Number", number);
                q.SetRequestHeader("X-Live-Sum", Sum("game\n" + where + "\n" + number + "\n" + body));
                string wrong = null;
                try
                {
                    sent = q.SendWebRequest();
                }
                // Unity refuses http without the setting for it.
                catch (InvalidOperationException e)
                {
                    wrong =
                        e.Message
                        + ". Project Settings > Player > Other Settings > Allow downloads over HTTP: Allowed In Development Builds";
                }
                if (sent != null)
                {
                    yield return sent;
                    if (q.result != UnityWebRequest.Result.Success)
                        wrong = q.responseCode == 403 ? "the code is another one there" : q.error;
                    else
                    {
                        string text = q.downloadHandler.text;
                        if (q.GetResponseHeader("X-Live-Sum") == Sum("server\n" + number + "\n" + text))
                            got[0] = text;
                        else
                            wrong = "somebody without the code answers there";
                    }
                }
                if (wrong != null && !hasWarned)
                    Debug.LogWarning("Live Link: " + Address + ": " + wrong, this);
                if (wrong == null && !isKnown)
                    Debug.Log("Live Link: " + Address + " sends the scripts", this);
                hasWarned = wrong != null;
                isKnown = wrong == null;
            }
        }

        string Sum(string text)
        {
            using (var sum = new HMACSHA256(Encoding.UTF8.GetBytes(Code)))
            {
                var hex = new StringBuilder();
                foreach (byte one in sum.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    hex.Append(one.ToString("x2"));
                return hex.ToString();
            }
        }
#endif
    }

#if UNITY_EDITOR
    // Live Link does nothing in a build for players, and its code would lie there for everybody to read. Unity gives the scenes of the build, and those of the project stay as they are.
    sealed class LiveLinkInRelease : UnityEditor.Build.IProcessSceneWithReport
    {
        public int callbackOrder
        {
            get { return 0; }
        }

        public void OnProcessScene(
            UnityEngine.SceneManagement.Scene scene,
            UnityEditor.Build.Reporting.BuildReport report
        )
        {
            // Without a report somebody pressed Play.
            if (report == null || (report.summary.options & UnityEditor.BuildOptions.Development) != 0)
                return;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (LiveLink one in root.GetComponentsInChildren<LiveLink>(true))
            {
                one.Address = one.Code = "";
                Debug.LogWarning(
                    "Live Link does nothing in a build for players, so this one has no Address and no Code of it: take the component out of the scene"
                );
            }
        }
    }
#endif
}
