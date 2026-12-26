#if UNITY_5_3_OR_NEWER
// The game behind events in Unity: what is the same in most games is here; your windows and your player are the abstract parts. DemoGame.cs fills them in with the simplest windows that Unity has.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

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

    public abstract class UnityGame : MonoBehaviour, IEventGame
    {
        [Tooltip("Your server, https only, without a / at the end. Requests and pictures come from there.")]
        public string server = "";

        [Tooltip("Seconds until a request counts as failed.")]
        public int timeout = 10;

        [Tooltip("The largest side of a picture from the server.")]
        public int picturePixels = 2048;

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
        public abstract void Give(Item item);
        public abstract void Sold(string offer);
        public abstract void ShowOffer(Offer offer, double secondsLeft);
        public abstract void HideOffer(string id);
        public abstract void ShowBadge(string text, double secondsLeft);
        public abstract void HideBadge();
        public abstract void ShowWindow(WindowContent content, Action<int> answer);

        // Files of the device, which a player can change. When a reward is worth something, keep it on your server.
        static string PathOf(string key)
        {
            return Path.Combine(Application.persistentDataPath, "events", key.Replace('/', '.') + ".txt");
        }

        public virtual string Load(string key)
        {
            string path = PathOf(key);
            // The one beside it is there when the game ended between the two last steps of Save.
            return File.Exists(path) ? File.ReadAllText(path)
                : File.Exists(path + ".part") ? File.ReadAllText(path + ".part")
                : null;
        }

        public virtual void Save(string key, string text)
        {
            string path = PathOf(key);
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (FileStream part = File.Create(path + ".part"))
            {
                part.Write(bytes, 0, bytes.Length);
                part.Flush(true);
            }
            if (File.Exists(path))
                File.Delete(path);
            File.Move(path + ".part", path);
        }

        public string Setting(string name)
        {
            return Settings.TryGetValue(name, out string value) ? value : null;
        }

        public void Request(string path, string body, int most, Action<int, string> answer)
        {
            StartCoroutine(Ask(path, body, most, answer));
        }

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
            var own = Resources.Load<Texture2D>("events/" + name);
            if (own != null)
            {
                Pictures[name] = own;
                answer(true);
            }
            else
                StartCoroutine(Bring(name, answer));
        }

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
                Pictures[name] = picture;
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
            return JsonUtility.FromJson<T>(json);
        }

        public string Write<T>(T value)
        {
            return JsonUtility.ToJson(value);
        }
    }
}
#endif
