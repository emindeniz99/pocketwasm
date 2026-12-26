#if !WASM_NO_LOADER
using System;
using System.IO;

namespace WasmCore
{
	/// <summary>Whether a game takes a file. It gets the name and the version that the game asked for, and the bytes. Instead of false it may throw a <see cref="WasmTrap"/> that says why not.</summary>
	public delegate bool FileCheck(string name, int version, byte[] file);

	/// <summary>Keeps downloaded modules in a folder. It does not download, because each game has its own way to do that. The last good file of a name stays until the next one is written whole.</summary>
	public sealed class Loader
	{
		readonly string folder;
		readonly FileCheck check;

		/// <summary>Whether the validator checks a module that the game took. It does so once: a file that <see cref="Keep"/> checked is only compared with its sum by <see cref="Find"/>. False: not at all, for modules that the machine that built them has checked.</summary>
		public bool Validate = true;

		/// <param name="folder">Where the files are, such as Application.persistentDataPath. It has to be there.</param>
		/// <param name="check">Says which files the game takes, each time that one is read. <c>Signature.Of(key)</c> is one. Null: every file, for modules that come over HTTPS from a server that you trust.</param>
		public Loader(string folder, FileCheck check)
		{
			this.folder = folder ?? throw new ArgumentNullException(nameof(folder));
			this.check = check;
		}

		// A name has two places in the folder. A new file goes to the free one, and then the other one is deleted. So when the game ends in between, one of the two is whole.
		string Path(string name, int place)
		{
			foreach (char c in name) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) throw new ArgumentException("a name has small letters, digits and -");
			return folder + "/" + name + "." + place;
		}

		// Behind the bytes stand their version, whether the validator of this format of the core took them, and the sum of all bytes before: a file that was not written to its end has another one.
		const int Tail = 12, Checked = 1;

		static byte[] Kept(string path, out int version, out int mark)
		{
			version = mark = 0;
			if (!File.Exists(path)) return null;
			byte[] b = File.ReadAllBytes(path);
			int length = b.Length - Tail;
			if (length < 0 || BitConverter.ToInt32(b, length + 8) != Reader.Sum(b, length + 8)) return null;
			version = BitConverter.ToInt32(b, length); mark = BitConverter.ToInt32(b, length + 4);
			Array.Resize(ref b, length);
			return b;
		}

		// place: 0 and 1 for modules, 2 and 3 for states.
		void Put(string name, int place, int version, int mark, byte[] file)
		{
			var b = new byte[file.Length + Tail];
			file.CopyTo(b, 0);
			BitConverter.GetBytes(version).CopyTo(b, file.Length);
			BitConverter.GetBytes(mark).CopyTo(b, file.Length + 4);
			BitConverter.GetBytes(Reader.Sum(b, file.Length + 8)).CopyTo(b, file.Length + 8);
			// Over a broken file, or the older of two: both are there only when the game ended before the last line of this function.
			bool first = Kept(Path(name, place), out int versionA, out _) == null || Kept(Path(name, place + 1), out int versionB, out _) != null && versionA < versionB;
			File.WriteAllBytes(Path(name, first ? place : place + 1), b);
			File.Delete(Path(name, first ? place + 1 : place));
		}

		/// <summary>Asks the game about a file and reads the module in it.</summary>
		/// <exception cref="WasmTrap">The game does not take it, or it is no module.</exception>
		public Module Read(string name, int version, byte[] file) { return Read(name, version, file, Validate); }

		Module Read(string name, int version, byte[] file, bool validate)
		{
			if (check != null && !check(name, version, file)) Fail.Malformed("the game does not take this file");
			return new Module(file, validate);
		}

		/// <summary>The newest module of this name from the folder, or null when there is none, or none from this version on that the game takes. Then download it and give it to <see cref="Keep"/>.</summary>
		public Module Find(string name, int version = 0)
		{
			byte[] a = Kept(Path(name, 0), out int versionA, out int markA), b = Kept(Path(name, 1), out int versionB, out int markB);
			for (int i = 0; i < 2; i++)
			{
				bool first = b == null || a != null && versionA > versionB;
				byte[] file = first ? a : b;
				if (file == null || (first ? versionA : versionB) < version) return null;
				try { return Read(name, first ? versionA : versionB, file, Validate && (first ? markA : markB) != Checked); }
				catch (WasmTrap) { if (first) a = null; else b = null; }
			}
			return null;
		}

		/// <summary>Reads the module in a file that was downloaded and keeps the file for the next start, in the place of the one before.
		/// An exception of the file system, such as for a full disk, passes to you; then use <see cref="Read"/>.</summary>
		public Module Keep(string name, int version, byte[] file)
		{
			Module module = Read(name, version, file);
#if !WASM_NO_VALIDATOR
			Put(name, 0, version, Validate ? Checked : 0, file);
#else
			Put(name, 0, version, 0, file);
#endif
			return module;
		}

		/// <summary>Keeps a state that <see cref="Instance.Save"/> gave, in the place of the one before: with it a script engine starts where it is ready. version: of the module, or any other number that changes when the state is of no use any more.</summary>
		public void KeepState(string name, int version, byte[] state) { Put(name, 2, version, 0, state); }

		/// <summary>The state that was kept with this version, for <see cref="Instance.Continue"/>, or null. A state of another module or of another build of the core is no state: <c>Continue</c> ends in a <see cref="WasmTrap"/>, so make a new instance then.</summary>
		public byte[] FindState(string name, int version)
		{
			for (int i = 2; i < 4; i++)
			{
				byte[] state = Kept(Path(name, i), out int kept, out _);
				if (state != null && kept == version) return state;
			}
			return null;
		}
	}
}
#endif
