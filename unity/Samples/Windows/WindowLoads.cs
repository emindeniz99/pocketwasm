#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace PocketWasm.Samples
{
    // Where windows come from: the game itself, Resources, or a file of a server.
    public sealed partial class Windows
    {
        /// <summary>The folder on your server, such as https://example.com/windows. A script says only a name, and the file is Address/android/name. Empty: windows come from the app alone.</summary>
        [GuestHidden]
        public string Address = "";

        /// <summary>A larger file is given up.</summary>
        [GuestHidden]
        public float MaxDownloadMegabytes = 64;

        /// <summary>A download that takes longer is given up, and so is one of which nothing has come after 30 seconds. 0: no limit.</summary>
        [GuestHidden]
        public int TimeoutSeconds = 300;

        /// <summary>Asked first for each window, when it is set: for a game that has its prefabs elsewhere, such as in Addressables. Gives null for a name that it does not know.</summary>
        [GuestHidden]
        public Func<string, Task<GameObject?>>? Finds;

        const int SecondsToAnswer = 30;
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

#if WASM_SAMPLE_BUNDLES
        // A file on its way.
        sealed class Loading
        {
            public string Name = "";
            public UnityWebRequest Request = null!;
            public double Asked;
            public string Stopped = ""; // why it was given up
            public bool HasCome; // the request is over, and Unity reads the prefab
            public TaskCompletionSource<bool> Done = new TaskCompletionSource<bool>();
        }

        readonly List<Loading> loads = new List<Loading>();
        readonly Dictionary<string, AssetBundle> files = new Dictionary<string, AssetBundle>();
#endif

        /// <summary>Gives a window that the game has already.</summary>
        [GuestHidden]
        public void Give(string name, GameObject prefab)
        {
            if (prefab.GetComponent<WindowParts>() == null)
                throw new InvalidOperationException(
                    "the window "
                        + name
                        + " has no component Window Parts. A prefab of a server finds it only when the app has the same class in an assembly of the same name"
                );
            prefabs[name] = prefab;
        }

        // The prefab, when it is there already.
        GameObject? Loaded(string name)
        {
            if (prefabs.TryGetValue(name, out GameObject? prefab) && prefab != null)
                return prefab;
            prefab = Resources.Load<GameObject>(name);
            if (prefab == null)
                return null;
            Give(name, prefab);
            return prefab;
        }

        /// <summary>Gets a window ready, from the app or from the server. Await it before open, best behind a loading screen. The device keeps the file: give a changed window a new name, such as offer-2.</summary>
        public async Task<bool> Load(string name)
        {
            // It becomes a part of an address.
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_'))
                    throw new ArgumentException("a window has small letters, digits, - and _ in its name: " + name);
            if (name.Length == 0 || name.Length > 60)
                throw new ArgumentException("a window has a name of 1 to 60 letters");
            if (Loaded(name) != null)
                return true;
            if (Finds != null && await Finds(name) is GameObject own && own != null)
            {
                Give(name, own);
                return true;
            }
            if (Address.Length == 0)
                throw new InvalidOperationException(
                    "no window " + name + " in Resources, and the game has no address of a server"
                );
#if WASM_SAMPLE_BUNDLES
            foreach (Loading one in loads)
                if (one.Name == name)
                    return await one.Done.Task;
            return await Ask(name).Done.Task;
#else
            throw new InvalidOperationException("this game has no module Unity Web Request Asset Bundle, so no server");
#endif
        }

        /// <summary>Lets go of a window that came from the server, and of its pictures. None of it may be open.</summary>
        public void Forget(string name)
        {
            if (shown.Exists(w => w.Name == name) || waiting.Exists(w => w.Name == name))
                throw new InvalidOperationException("the window " + name + " is open");
            prefabs.Remove(name);
#if WASM_SAMPLE_BUNDLES
            if (!files.TryGetValue(name, out AssetBundle? file))
                return;
            files.Remove(name);
            file.Unload(true);
#endif
        }

        /// <summary>The folder for this device: a file for Android is of no use on an iPhone.</summary>
        [GuestHidden]
        public static string Platform
        {
            get
            {
#if UNITY_EDITOR
                return "other";
#else
                return Application.platform == RuntimePlatform.Android ? "android"
                    : Application.platform == RuntimePlatform.IPhonePlayer ? "ios"
                    : Application.platform == RuntimePlatform.WebGLPlayer ? "web"
                    : "other";
#endif
            }
        }

        Sprite? InFile(string window, string name)
        {
#if WASM_SAMPLE_BUNDLES
            if (files.TryGetValue(window, out AssetBundle? file))
                return file.LoadAsset<Sprite>(name);
#endif
            return null;
        }

#if WASM_SAMPLE_BUNDLES
        Loading Ask(string name)
        {
            string address = Address.TrimEnd('/') + "/" + Platform + "/" + name;
            // Unity keeps the file on the device by its name and this version, so the next start does not ask the server.
            UnityWebRequest q = UnityWebRequestAssetBundle.GetAssetBundle(address, 1, 0);
            q.timeout = TimeoutSeconds;
            // Another server is none that you chose.
            q.redirectLimit = 0;
            var load = new Loading
            {
                Name = name,
                Request = q,
                Asked = Time.realtimeSinceStartupAsDouble,
            };
            UnityWebRequestAsyncOperation sent;
            try
            {
                sent = q.SendWebRequest();
            }
            // Unity refuses http without the setting for it.
            catch (InvalidOperationException e)
            {
                q.Dispose();
                throw new InvalidOperationException(e.Message + ": " + address);
            }
            loads.Add(load);
            sent.completed += done => Came(load, address);
            return load;
        }

        void Came(Loading load, string address)
        {
            // The script ended meanwhile.
            if (!loads.Contains(load))
                return;
            load.HasCome = true;
            using (UnityWebRequest q = load.Request)
            {
                AssetBundle? file = null;
                // Asked before GetContent: after a file that Unity cannot read it is no success any more.
                bool hasCome = q.result == UnityWebRequest.Result.Success;
                if (hasCome)
                    file = DownloadHandlerAssetBundle.GetContent(q);
                if (file == null)
                {
#if !UNITY_WEBGL
                    // The device has kept it by its name already, and would never ask for the right one.
                    if (hasCome)
                        Caching.ClearAllCachedVersions(load.Name);
#endif
                    string why =
                        load.Stopped.Length > 0
                            ? load.Stopped
                            : q.error ?? "it is no file with a window for this version of Unity";
                    End(load, "the window " + load.Name + " did not come: " + why + ": " + address);
                    return;
                }
                files[load.Name] = file;
                AssetBundleRequest all = file.LoadAllAssetsAsync<GameObject>();
                all.completed += done =>
                {
                    if (!loads.Contains(load))
                        return;
                    foreach (UnityEngine.Object one in all.allAssets)
                        if (
                            one is GameObject o
                            && o.GetComponent<WindowParts>() != null
                            && !prefabs.ContainsKey(load.Name)
                        )
                            Give(load.Name, o);
                    if (prefabs.ContainsKey(load.Name))
                    {
                        End(load, "");
                        return;
                    }
                    Forget(load.Name);
                    End(
                        load,
                        "the file "
                            + address
                            + " has no prefab with the component Window Parts. The app needs the same class in an assembly of the same name"
                    );
                };
            }
        }

        void End(Loading load, string error)
        {
            loads.Remove(load);
            if (error.Length > 0)
                load.Done.TrySetException(new InvalidOperationException(error));
            else
                load.Done.TrySetResult(true);
        }
#endif

        void Watch(float seconds)
        {
#if WASM_SAMPLE_BUNDLES
            // From the back: a request that is given up can end here and now.
            for (int i = loads.Count - 1; i >= 0; i--)
            {
                Loading one = loads[i];
                if (one.Stopped.Length > 0 || one.HasCome)
                    continue;
                if (one.Request.downloadedBytes > MaxDownloadMegabytes * 1e6)
                    one.Stopped = "it has more than " + MaxDownloadMegabytes + " MB";
#if !UNITY_WEBGL || UNITY_EDITOR
                // Not in WebGL, where nobody has tried when the first byte is told.
                else if (
                    TimeoutSeconds > 0
                    && one.Request.downloadedBytes == 0
                    && Time.realtimeSinceStartupAsDouble > one.Asked + SecondsToAnswer
                )
                    one.Stopped = "nothing came in " + SecondsToAnswer + " seconds";
#endif
                if (one.Stopped.Length > 0)
                    one.Request.Abort();
            }
#endif
        }

        void EndLoads()
        {
#if WASM_SAMPLE_BUNDLES
            Loading[] left = loads.ToArray();
            loads.Clear();
            foreach (Loading one in left)
                if (!one.HasCome)
                {
                    one.Request.Abort();
                    one.Request.Dispose();
                }
            foreach (KeyValuePair<string, AssetBundle> one in files)
                if (one.Value != null)
                    one.Value.Unload(true);
            files.Clear();
#endif
            prefabs.Clear();
        }
    }
}
#endif
