#nullable disable
#if UNITY_5_3_OR_NEWER
// The game behind events in Unity: what is the same in most games is here; your windows and your player are the abstract parts. DemoGame.cs fills them in with the simplest windows that Unity has.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using PocketWasm;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>The store. Unity IAP or another package goes behind it; StandInShop is for tests and sells nothing.</summary>
    public interface IShop
    {
        void Find(string[] ids, Action<Product[]> answer);

        /// <summary>Answers bought only when your server has checked the receipt and the player has what was sold.</summary>
        void Buy(string id, Action<string> answer);
    }

    public sealed class StandInShop : IShop
    {
        public void Find(string[] ids, Action<Product[]> answer)
        {
            answer(Array.ConvertAll(ids, id => new Product
                {
                    id = id,
                    title = id,
                    price = "no real price",
                }));
        }

        public void Buy(string id, Action<string> answer)
        {
            Debug.Log("the stand-in of the store sells nothing: " + id);
            answer("cancelled");
        }
    }

    public abstract class UnityGame : MonoBehaviour, IEventGame, IEventFacts
    {
        [Tooltip("Your server, https only, without a / at the end. Requests and pictures come from there.")]
        public string server = "";

        [Tooltip("Seconds until a request counts as failed, also that of a picture, which can have 2 MB.")]
        public int timeout = 30;

        [Tooltip("The largest side of a picture from the server.")]
        public int picturePixels = 2048;

        [Header(
            "Events from your server: only those that your team signed. Without a key, whoever can write there decides"
        )]
        [Tooltip("The text behind base64: that tools/sign.mjs new-key prints. Needs the tick Signed modules")]
        public string publicKey = "";

        [Tooltip("With a key: the name of this game, as in apps.json beside game.d.ts")]
        public string gameId = "";

        [Tooltip("With a key: store, test or another name of yours. A build takes only events for its own channel")]
        public string channel = "store";

        public IShop Shop = new StandInShop();

        /// <summary>The settings from your server or from a service such as Remote Config. Fill it before an event begins.</summary>
        public readonly Dictionary<string, string> Settings = new Dictionary<string, string>();
        protected readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();
        AudioSource speaker;

        public abstract string PlayerName { get; }
        public abstract int Level { get; }
        public abstract int Coins { get; }
        public abstract string[] Bought { get; }
        public abstract void Pay(int price);
        public abstract void AskToPay(int price, Action<bool> answer);

        /// <summary>The account of the player: a group is the same on each of their phones, and each account has files of its own on this one. Null: one for this phone. Log in before the first event begins. When somebody else logs in, end all events and make a new game object: an open event would write into the files of the other one.</summary>
        public virtual string Player
        {
            get { return null; }
        }

        /// <summary>Goes with <see cref="Player"/>: 16 letters or more of your own that nobody outside of the team knows.</summary>
        public virtual string Secret
        {
            get { return null; }
        }

        // What Unity calls the languages, and what the web does.
        const string languages =
            "Arabic ar Chinese zh ChineseSimplified zh ChineseTraditional zh Czech cs Danish da Dutch nl English en Finnish fi French fr German de Greek el Hebrew he Hungarian hu Indonesian id Italian it Japanese ja Korean ko Norwegian no Polish pl Portuguese pt Romanian ro Russian ru Spanish es Swedish sv Thai th Turkish tr Ukrainian uk Vietnamese vi";

        /// <summary>language: that of the phone; give the one that your game shows. country: Unity does not know it; your server may.</summary>
        public virtual Facts Facts
        {
            get
            {
                string[] all = languages.Split(' ');
                int place = Array.IndexOf(all, Application.systemLanguage.ToString());
                RuntimePlatform on = Application.platform;
                // By the clock of the server when it has said the time: that of the phone can be wrong.
                double today = Math.Floor(Now / 86400000);
                // No event has a name with a dot.
                if (!double.TryParse(Load("host.first"), out double first))
                    Save("host.first", (first = today) + "");
                return new Facts
                {
                    language = place < 0 ? "" : all[place + 1],
                    platform =
                        on == RuntimePlatform.IPhonePlayer ? "ios"
                        : on == RuntimePlatform.Android ? "android"
                        : on == RuntimePlatform.WebGLPlayer ? "web"
                        : "other",
                    app = Application.version,
                    days = (int)Math.Max(0, today - first),
                    minutesFromUtc = (int)
                        TimeZoneInfo
                            .Local.GetUtcOffset(
                                new DateTime(621355968000000000 + (long)(Now * 10000), DateTimeKind.Utc)
                            )
                            .TotalMinutes,
                };
            }
        }

        /// <summary>Put the names of your things in the language of the player here.</summary>
        public virtual string NameOf(Item[] items)
        {
            return string.Join(", ", Array.ConvertAll(items, one => one.count + " " + one.kind));
        }

        public abstract void Give(string giving, Item[] items);
        public abstract void Sold(string offer);
        public abstract void ShowOffer(string eventName, Offer offer, double secondsLeft);
        public abstract void HideOffer(string eventName, string id);
        public abstract void ShowBadge(string eventName, string text, double secondsLeft);
        public abstract void HideBadge(string eventName);
        public abstract void ShowWindow(string eventName, WindowContent content, Action<int> answer);

        // The class Loader, which keeps the modules of events too: each save is whole or not there, whenever the game ends, and the one before stays beside it. A player can change them: when a reward is worth something, keep it on your server. tools/scripts/docs/your-server.md says what that has to do.
        static Loader files;

        // Held as long as the game runs: a second one, on a computer, would write over what this one saved.
        static FileStream mine;

        // What was read or written before: a script may look as often as it likes.
        static readonly Dictionary<string, string> texts = new Dictionary<string, string>();
        static readonly Dictionary<string, int> versions = new Dictionary<string, int>();
        static string whose,
            folder;

        // The file that Loader looks at.
        static byte[] seen;
        static int version;

        // One folder for all games of this kind. Two players of one phone share nothing.
        Loader Files()
        {
            string player = Player ?? "";
            if (files != null && whose == player)
                return files;
            Forget();
            folder = Path.Combine(Application.persistentDataPath, "events");
            // An account can have any letters.
            if (player != "")
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    folder = Path.Combine(
                        folder,
                        "of-"
                            + BitConverter
                                .ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(player)), 0, 16)
                                .Replace("-", "")
                    );
            Directory.CreateDirectory(folder);
            mine = new FileStream(
                Path.Combine(folder, "in-use"),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None
            );
#if (UNITY_STANDALONE || UNITY_EDITOR) && !NET5_0_OR_GREATER
            // FileShare.None of Mono and IL2CPP keeps out their own process only, except on Windows.
            try
            {
                mine.Lock(0, 1);
            }
            catch
            {
                mine.Dispose();
                mine = null;
                throw;
            }
#endif
            whose = player;
            return files = new Loader(folder, (name, of, file) =>
            {
                seen = file;
                version = of;
                return file.Length >= Head;
            }) { Validate = false };
        }

        // New projects of Unity 6.6 keep the static fields when somebody presses Play again. Who deleted the files meanwhile wants a new player.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            // Else the folder stays taken, and the second Play has no event.
            mine?.Dispose();
            mine = null;
            files = null;
            texts.Clear();
            versions.Clear();
        }

        // Loader keeps modules. A text goes into an empty one, in a section that means nothing to WebAssembly: its number, its length in five bytes, and a name of one letter.
        const int Head = 16;

        static byte[] Dressed(string text)
        {
            int length = Encoding.UTF8.GetByteCount(text);
            var file = new byte[Head + length];
            new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 0 }.CopyTo(file, 0);
            for (int i = 0; i < 5; i++)
                file[9 + i] = (byte)(length + 2 >> 7 * i & 127 | (i < 4 ? 128 : 0));
            file[14] = 1;
            file[15] = (byte)'t';
            Encoding.UTF8.GetBytes(text, 0, text.Length, file, Head);
            return file;
        }

        // Loader takes small letters, digits and -, and Windows does not know weekend from Weekend: weekend/given is key-weekend-2fgiven.
        static string FileOf(string key)
        {
            var name = new StringBuilder("key-");
            foreach (byte one in Encoding.UTF8.GetBytes(key))
                if (one >= 'a' && one <= 'z' || one >= '0' && one <= '9')
                    name.Append((char)one);
                else
                    name.Append('-').Append(one.ToString("x2"));
            return name.ToString();
        }

        public virtual string Load(string key)
        {
            Loader from = Files();
            if (texts.TryGetValue(key, out string text))
                return text;
            string name = FileOf(key);
            // One that another program has open is not a player who has nothing yet: an IOException. Loader would say that there is none, so they stay open until it has looked.
            var held = new FileStream[2];
            bool isThere;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    string file = folder + "/" + name + "." + i;
                    if (!File.Exists(file))
                        continue;
                    // The game may have ended before this file was on the disk. What happens next rests on it.
                    using (var to = new FileStream(file, FileMode.Open, FileAccess.ReadWrite))
                        to.Flush(true);
                    held[i] = File.OpenRead(file);
                }
                isThere = from.Find(name) != null;
            }
            finally
            {
                held[0]?.Dispose();
                held[1]?.Dispose();
            }
            versions[key] = isThere ? version : 0;
            return texts[key] = isThere ? Encoding.UTF8.GetString(seen, Head, seen.Length - Head) : null;
        }

        public virtual void Save(string key, string text)
        {
            Loader to = Files();
            if (!versions.ContainsKey(key))
                Load(key);
            int next = versions[key] == int.MaxValue ? 1 : versions[key] + 1;
            // When this fails, the next look is at the disk: the file may be there all the same, with this number.
            texts.Remove(key);
            versions.Remove(key);
            // This one counts, whatever version a file says that it has.
            to.Keep(FileOf(key), next, Dressed(text), next);
            versions[key] = next;
            texts[key] = text;
        }

        double serverTime = -1,
            serverAt;

        /// <summary>Whether a server has said what time it is, since the game began.</summary>
        public bool HasServerTime
        {
            get { return serverTime >= 0; }
        }

        /// <summary>Milliseconds since 1970 by the clock of the phone.</summary>
        protected virtual double OwnClock
        {
            get { return (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0; }
        }

        /// <summary>Milliseconds since 1970: the time of the server of the last <see cref="Download"/>, or that of the phone, which a player can change.</summary>
        public double Now
        {
            get { return HasServerTime ? serverTime + (Time.realtimeSinceStartup - serverAt) * 1000 : OwnClock; }
        }

        /// <summary>A file of a server: over HTTPS, from this server and no other, at most so many bytes, and with the timeout of this game. Null: there is none. For <c>yield return</c>.</summary>
        public Coroutine Download(string address, int most, Action<byte[]> answer)
        {
            return StartCoroutine(Get(address, most, answer));
        }

        IEnumerator Get(string address, int most, Action<byte[]> answer)
        {
            if (!address.StartsWith("https://", StringComparison.Ordinal))
            {
                Debug.LogWarning("events come over https only: " + address);
                answer(null);
                yield break;
            }
            using (UnityWebRequest ask = UnityWebRequest.Get(address))
            {
                var got = new Few(most);
                ask.downloadHandler.Dispose();
                ask.downloadHandler = got;
                ask.timeout = timeout;
                ask.redirectLimit = 0;
                yield return ask.SendWebRequest();
                bool good = ask.result == UnityWebRequest.Result.Success && !got.TooLong;
                if (
                    good
                    && DateTime.TryParse(
                        ask.GetResponseHeader("Date"),
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AdjustToUniversal
                            | System.Globalization.DateTimeStyles.AssumeUniversal,
                        out DateTime time
                    )
                )
                {
                    // A CDN says how long it has had the file.
                    double.TryParse(
                        ask.GetResponseHeader("Age"),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out double age
                    );
                    serverTime = (time.Ticks - 621355968000000000) / 10000.0 + age * 1000;
                    serverAt = Time.realtimeSinceStartup;
                }
                answer(good ? got.Bytes : null);
            }
        }

        /// <summary>What a NAME.json from a server says, or null when this game does not follow it; the Console says why. With a key it has to be signed for this game and channel, and no older one than this phone has followed: an event that is over does not come back.</summary>
        public About Follow(string name, byte[] json)
        {
            string why;
            try
            {
                bool isSigned = !string.IsNullOrEmpty(publicKey);
                if (isSigned && string.IsNullOrEmpty(gameId))
                    throw new InvalidOperationException("a key needs Game Id");
                if (isSigned && !EventOrder.IsSigned(json, Convert.FromBase64String(publicKey)))
                    why = "the signature is wrong or missing";
                else
                {
                    var about = Read<About>(Encoding.UTF8.GetString(json));
                    if (about == null || about.name != name)
                        why = "it is no event with this name";
                    else if (!isSigned)
                        return about;
                    else
                    {
                        // No event can write there.
                        string key = name + "/serial",
                            sum;
                        using (var sha = System.Security.Cryptography.SHA256.Create())
                            sum = Convert.ToBase64String(sha.ComputeHash(json));
                        string[] had = (Load(key) ?? "").Split(' ');
                        int.TryParse(had[0], out int last);
                        why = EventOrder.Refusal(about, gameId, channel, last);
                        // One number is one order: of two that the team signed, the first one stays.
                        if (why == null && about.serial == last && had.Length > 1 && had[1] != sum)
                            why = "this phone has followed another order with the number " + last;
                        if (why == null)
                        {
                            if (about.serial > last || had.Length < 2)
                                Remember(key, about.serial + " " + sum);
                            return about;
                        }
                    }
                }
            }
            catch (ArgumentException e)
            {
                why = e.Message;
            }
            catch (FormatException e)
            {
                why = e.Message;
            }
            Debug.LogWarning("no event " + name + ": " + why);
            return null;
        }

        // A phone that is full plays the event all the same.
        void Remember(string key, string text)
        {
            try
            {
                Save(key, text);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
            }
        }

        public string Setting(string name)
        {
            return Settings.TryGetValue(name, out string value) ? value : null;
        }

        public void Request(string path, string body, int most, Action<int, string> answer)
        {
            StartCoroutine(Ask(path, body, most, answer));
        }

        /// <summary>Each request of an event to your server, just before it is sent. Say here who asks: <c>request.SetRequestHeader("Authorization", "Bearer " + token)</c>. No script sees it. Pictures and the files of events do not come here: they may lie on a CDN.</summary>
        protected virtual void Before(UnityWebRequest request) { }

        IEnumerator Ask(string path, string body, int most, Action<int, string> answer)
        {
            if (!server.StartsWith("https://", StringComparison.Ordinal))
            {
                answer(0, "");
                yield break;
            }
            using (var ask = new UnityWebRequest(server + path, body == null ? "GET" : "POST"))
            {
                var got = new Few(most);
                ask.downloadHandler = got;
                ask.timeout = timeout;
                // Another server is none that you chose.
                ask.redirectLimit = 0;
                if (body != null)
                {
                    ask.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    ask.SetRequestHeader("Content-Type", "application/json");
                }
                Before(ask);
                yield return ask.SendWebRequest();
                bool failed =
                    ask.result == UnityWebRequest.Result.ConnectionError
                    || ask.result == UnityWebRequest.Result.DataProcessingError
                    || got.TooLong;
                answer(failed ? 0 : (int)ask.responseCode, failed ? "" : Encoding.UTF8.GetString(got.Bytes));
            }
        }

        /// <summary>A picture of the game in Resources/events, or one of the server under /events/pictures.</summary>
        public void LoadPicture(string name, Action<bool> answer)
        {
            if (Pictures.ContainsKey(name))
            {
                users[name]++;
                answer(true);
                return;
            }
            var own = Resources.Load<Texture2D>("events/" + name);
            if (own != null)
            {
                Pictures[name] = own;
                users[name] = 1;
                answer(true);
            }
            else
                StartCoroutine(Bring(name, answer));
        }

        public void DropPicture(string name)
        {
            // Two events may show the same one.
            if (!Pictures.TryGetValue(name, out Texture2D picture) || --users[name] > 0)
                return;
            Pictures.Remove(name);
            // One of Resources belongs to the app, and Unity frees it.
            if (brought.Remove(picture))
                Destroy(picture);
        }

        readonly Dictionary<string, int> users = new Dictionary<string, int>();
        readonly HashSet<Texture2D> brought = new HashSet<Texture2D>();

        IEnumerator Bring(string name, Action<bool> answer)
        {
            if (!server.StartsWith("https://", StringComparison.Ordinal))
            {
                answer(false);
                yield break;
            }
            using (UnityWebRequest ask = UnityWebRequest.Get(server + "/events/pictures/" + name + ".png"))
            {
                var got = new Few(2000000);
                ask.downloadHandler.Dispose();
                ask.downloadHandler = got;
                ask.timeout = timeout;
                ask.redirectLimit = 0;
                yield return ask.SendWebRequest();
                byte[] file = got.Bytes;
                // Its size stands in the file. A small file can say that it is huge, so look before Unity makes room for it.
                if (
                    ask.result != UnityWebRequest.Result.Success
                    || got.TooLong
                    || file.Length < 24
                    || file[0] != 0x89
                    || Side(file, 16) > picturePixels
                    || Side(file, 20) > picturePixels
                )
                {
                    answer(false);
                    yield break;
                }
                var picture = new Texture2D(2, 2);
                if (!picture.LoadImage(file, true))
                {
                    Destroy(picture);
                    answer(false);
                    yield break;
                }
                // Another event may have brought it meanwhile.
                if (Pictures.ContainsKey(name))
                {
                    Destroy(picture);
                    users[name]++;
                }
                else
                {
                    Pictures[name] = picture;
                    users[name] = 1;
                    brought.Add(picture);
                }
                answer(true);
            }
        }

        static uint Side(byte[] png, int at)
        {
            return (uint)(png[at] << 24 | png[at + 1] << 16 | png[at + 2] << 8 | png[at + 3]);
        }

        // Ends a download that is too long while it runs, and not when the memory is full.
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
                if (all.Length + length > most)
                {
                    TooLong = true;
                    return false;
                }
                all.Write(data, 0, length);
                return true;
            }
        }

        /// <summary>A clip in Resources/events.</summary>
        public void PlaySound(string name)
        {
            var clip = Resources.Load<AudioClip>("events/" + name);
            if (clip == null)
            {
                Debug.LogWarning("an event wants a sound that is not there: " + name);
                return;
            }
            if (speaker == null)
                speaker = gameObject.AddComponent<AudioSource>();
            speaker.PlayOneShot(clip);
        }

        /// <summary>A prefab in Resources/events, which goes after five seconds.</summary>
        public void PlayEffect(string name)
        {
            var effect = Resources.Load<GameObject>("events/" + name);
            if (effect == null)
            {
                Debug.LogWarning("an event wants an effect that is not there: " + name);
                return;
            }
            Destroy(Instantiate(effect, transform), 5);
        }

        public void FindProducts(string[] ids, Action<Product[]> answer)
        {
            Shop.Find(ids, answer);
        }

        public void Buy(string id, Action<string> answer)
        {
            Shop.Buy(id, answer);
        }

        public T Read<T>(string json)
        {
            // Some editors on Windows put a mark (BOM) in front of a file, which JsonUtility does not read.
            return JsonUtility.FromJson<T>(json.TrimStart('\uFEFF'));
        }

        public string Write<T>(T value)
        {
            return JsonUtility.ToJson(value);
        }
    }
}
#endif
