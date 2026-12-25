using System;
using System.IO;
using UnityEngine;

namespace WasmCore
{
	/// <summary>Where a <see cref="WasmBehaviour"/> has its module from.</summary>
	public enum WasmSource
	{
		/// <summary>A .wasm file of the project.</summary>
		Asset,
		/// <summary>A file on the device.</summary>
		File,
		/// <summary>A server.</summary>
		Url
	}

	/// <summary>
	/// Runs a WebAssembly module: loads it, starts it, calls one of its functions in each frame if you want, and shows what goes wrong in the Console with the name of the module.
	/// Give it functions of the game with <see cref="Imports"/> in an Awake: the module starts in Start.
	/// </summary>
	[AddComponentMenu("Scripts/WebAssembly")]
	public sealed class WasmBehaviour : MonoBehaviour
	{
		[Tooltip("Where the module comes from")] public WasmSource Source;
		[Tooltip("For Asset: a .wasm file of the project")] public WasmFile Asset;
		[Tooltip("For File: a path, below Application.persistentDataPath if it does not begin at the root. For Url: the address")] public string Place = "";
		[Tooltip("For File and Url: 32 bytes as base64, which tools/sign.mjs prints. With it only modules are taken that this key signed. Needs the tick Signed modules")] public string PublicKey = "";
		[Tooltip("With a public key: the name that the module is signed for. With the tick Kept modules a module of a server stays on the device under this name, and the next start does not ask the server. Small letters, digits and -")] public string KnownAs = "";
		[Tooltip("The version that belongs to the name. Raise it to get a newer module than the one on the device")] public int Version;
		[Tooltip("A function to call when the module is there. Empty: none. _initialize is called by itself")] public string StartFunction = "";
		[Tooltip("A function to call in each frame. Empty: none. It may take the seconds since the last frame, as float or double")] public string FrameFunction = "";
		[Tooltip("Millions of steps for the start and for each call. A step is about one instruction")] public float MillionSteps = 500;
		[Tooltip("Millions of steps for the function of each frame")] public float MillionStepsPerFrame = 20;
		[Tooltip("The most memory that the module may use, with what the engine keeps of it")] public int Megabytes = 64;

		readonly Limits limits = new Limits();
		readonly long[] seconds = new long[1], nothing = new long[0];
		Function frame;
		long[] frameArguments;
		bool isDouble;

		/// <summary>What the module may import. Add functions of the game before the first frame of this component.</summary>
		public Imports Imports { get; private set; } = new Imports();

		/// <summary>Makes the instance, in place of <c>new Instance(module, imports, store)</c>: for one that goes on from a saved state, with <c>Instance.Continue</c>. Then _initialize is not called.</summary>
		public Func<Module, Imports, Store, Instance> Make;

		/// <summary>Comes once, when the module has started.</summary>
		public event Action<WasmBehaviour> Started;

		/// <summary>The module that runs, or null: not loaded yet, or an error. Its limits are those of this component.</summary>
		public Instance Instance { get; private set; }

		/// <summary>What went wrong, as the Console shows it, or null. After an error in the function of a frame it is not called any more.</summary>
		public string Error { get; private set; }

		/// <summary>The name for the Console: that of the asset, or the last part of the place.</summary>
		public string ModuleName
		{
			get
			{
				if (Source == WasmSource.Asset) return Asset != null ? Asset.name : "no file";
				string place = Place.Split('?')[0];
				return place.Substring(place.LastIndexOfAny(new[] { '/', '\\' }) + 1);
			}
		}

		/// <summary>Adds a component that runs a module of the project. It starts with the next frame, so you can set the rest before.</summary>
		public static WasmBehaviour Create(GameObject to, WasmFile file)
		{
			var b = to.AddComponent<WasmBehaviour>();
			b.Asset = file;
			return b;
		}

		/// <summary>Calls a function of the module: <c>b.Call("add", 2, 3)</c>. Floating point: <see cref="Bits"/>. An error is a <see cref="WasmTrap"/> for you, and is not in the Console.</summary>
		public long Call(string function, params long[] arguments)
		{
			if (Instance == null) throw new InvalidOperationException(Error ?? ModuleName + " is not loaded yet: use Started");
			limits.Fuel = Steps(MillionSteps);
			return Instance.Call(function, arguments);
		}

		static long Steps(float millions) { return (long)(millions * 1e6); }

		void Start()
		{
			if (Source == WasmSource.Url)
			{
#if WASM_URL
				Download();
#else
				Fail("load it", "modules from a server are not in this game: Project Settings > WebAssembly, tick \"Modules from a server\"");
#endif
				return;
			}
			try
			{
				if (Source == WasmSource.Asset)
				{
					if (Asset == null) throw new InvalidOperationException("the component has no file");
					Begin(new Module(Asset.bytes, !Asset.isChecked));
				}
				else Begin(Read(File.ReadAllBytes(Path.Combine(Application.persistentDataPath, Place))));
			}
			catch (Exception e) { Fail("load it", e); }
		}

		// Whether the key signed a file from outside. A key without the part that checks it is an error: to take the module then would be worse than none.
		bool IsGood(int version, byte[] file)
		{
			if (PublicKey.Length == 0) return true;
#if WASM_SIGNATURES
			return Signature.Of(Convert.FromBase64String(PublicKey))(KnownAs, version, file);
#else
			throw new NotSupportedException("signatures are not in this game: Project Settings > WebAssembly, tick \"Signed modules\"");
#endif
		}

		Module Read(byte[] file)
		{
			if (!IsGood(Version, file)) throw new InvalidOperationException("this key did not sign it as " + KnownAs + ", version " + Version);
			return new Module(file, true, (long)Megabytes << 20);
		}

#if WASM_LOADER && WASM_URL
		// Null: the module is not to be kept.
		Loader Kept()
		{
			if (KnownAs.Length == 0) return null;
			string folder = Path.Combine(Application.persistentDataPath, "wasm");
			Directory.CreateDirectory(folder);
			// The validator has seen the file when it came.
			return new Loader(folder, (name, version, file) => IsGood(version, file)) { Validate = false };
		}
#endif

#if WASM_URL
		// With a callback and not as a coroutine: with that, the stripping level Minimal keeps 23 KB of all kinds of lists of .NET.
		void Download()
		{
#if WASM_LOADER
			Module kept;
			try { kept = Kept()?.Find(KnownAs, Version); }
			catch (Exception e) { Fail("load it", e); return; }
			if (kept != null) { Begin(kept); return; }
#endif
			var request = UnityEngine.Networking.UnityWebRequest.Get(Place);
			request.SendWebRequest().completed += done =>
			{
				using (request)
				{
					if (this == null) return; // the object is gone
					if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { Fail("load it", request.error + ": " + Place); return; }
					Module module;
					try
					{
						byte[] file = request.downloadHandler.data;
						module = Read(file);
#if WASM_LOADER
						try { Kept()?.Keep(KnownAs, Version, file); }
						catch (IOException) { } // no room on the device: it runs, and is loaded again the next time
#endif
					}
					catch (Exception e) { Fail("load it", e); return; }
					Begin(module);
				}
			};
		}
#endif

		internal Store NewStore() { return new Store(limits); }

		void Begin(Module module)
		{
			string doing = "start it";
			try
			{
				limits.Fuel = Steps(MillionSteps);
				limits.Bytes = (long)Megabytes << 20;
				Store store = NewStore();
#if WASM_WASI
				new Wasi { Arguments = new[] { ModuleName }, Write = Print }.AddTo(Imports, module);
#endif
				Instance made = Make != null ? Make(module, Imports, store) : new Instance(module, Imports, store);
				if (Make == null && made.Export("_initialize") is Function) made.Call("_initialize");
				if (StartFunction.Length > 0)
				{
					doing = "call " + StartFunction;
					try { made.Call(StartFunction); }
					catch (WasmTrap e) when (e.Kind == TrapKind.Exit && e.Code == 0) { }
#if WASM_WASI
					if (line.Length > 0) EndLine(1);
#endif
				}
				if (FrameFunction.Length > 0)
				{
					doing = "call " + FrameFunction;
					Function f = made.Function(FrameFunction);
					string takes = f.Signature.Split(':')[0];
					if (takes.Length > 0 && takes != "f" && takes != "d") throw new InvalidOperationException("it has the signature " + f.Signature + ". A function for each frame takes nothing, or the seconds as float or double");
					frameArguments = takes.Length == 0 ? nothing : seconds;
					isDouble = takes == "d";
					frame = f;
				}
				Instance = made;
			}
			catch (Exception e) { Fail(doing, e); return; }
			Started?.Invoke(this);
		}

		void Update()
		{
			if (frame == null) return;
			seconds[0] = isDouble ? Bits.Of((double)Time.deltaTime) : Bits.Of(Time.deltaTime);
			limits.Fuel = Steps(MillionStepsPerFrame);
			// When the core can pause a call, the rest of a long one goes on here in the next frame.
			try { frame.Call(frameArguments); }
			catch (Exception e) { frame = null; Fail("call " + FrameFunction + ", which is not called any more", e); }
		}

		void Fail(string doing, Exception e)
		{
			// Of the engine only the message says something; of the game's own functions the place too.
			var trap = e as WasmTrap;
			Fail(doing, trap != null ? trap.Kind + ": " + trap.Message + (trap.Kind == TrapKind.Exit ? " with " + trap.Code : Hint(trap.Message)) : e is IOException || e is InvalidOperationException || e is NotSupportedException ? e.Message : e.ToString());
		}

		void Fail(string doing, string why)
		{
			Error = "WebAssembly: " + ModuleName + ": could not " + doing + ": " + why;
			Debug.LogError(Error, this);
		}

		/// <summary>For an error that a tick of the page Project Settings > WebAssembly can cause: which one. Nothing in a finished game.</summary>
		internal static string Hint(string message)
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			string off = "";
#if !WASM_WASI
			if (message.StartsWith("unknown import: wasi_snapshot_preview1", StringComparison.Ordinal)) off += ", \"WASI\"";
#endif
			if (message == "illegal opcode" || message == "malformed value type" || message.StartsWith("malformed section id", StringComparison.Ordinal))
			{
#if !WASM_SIMD
				off += ", \"SIMD\"";
#endif
#if !WASM_EXCEPTIONS
				off += ", \"Exceptions\"";
#endif
#if !WASM_TAIL_CALLS
				off += ", \"Tail calls\"";
#endif
			}
			if (off.Length > 0) return ". If the module uses what is not in this game: Project Settings > WebAssembly, tick " + off.Substring(2);
#endif
			return "";
		}

#if WASM_WASI
		readonly System.Text.StringBuilder line = new System.Text.StringBuilder();
		readonly System.Text.Decoder decoder = System.Text.Encoding.UTF8.GetDecoder(); // a letter can stand in two pieces

		// What the program prints, a line at a time.
		void Print(int stream, byte[] bytes)
		{
			var text = new char[bytes.Length + 1];
			int length = decoder.GetChars(bytes, 0, bytes.Length, text, 0);
			for (int i = 0; i < length; i++)
			{
				if (text[i] != '\n') line.Append(text[i]);
				if (text[i] == '\n' || line.Length == 10000) EndLine(stream);
			}
		}

		void EndLine(int stream)
		{
			if (stream == 2) Debug.LogWarning(ModuleName + ": " + line, this); else Debug.Log(ModuleName + ": " + line, this);
			line.Length = 0;
		}
#endif
	}
}
