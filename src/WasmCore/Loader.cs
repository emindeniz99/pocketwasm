#if WASM_LOADER || WASM_SIGNATURES
using System;

namespace WasmCore
{
	/// <summary>Whether a game takes a file. It gets the name and the version that the game asked for, and the bytes.</summary>
	public delegate bool FileCheck(string name, int version, byte[] file);
#if WASM_LOADER

	/// <summary>Keeps downloaded modules in a folder. It does not download, because each game has its own way to do that. The last good file of a name stays until the next one is written whole.</summary>
	public sealed class Loader
	{
		readonly string folder;
		readonly FileCheck check;

		/// <summary>Whether the validator checks a module that the game took. When the machine that built it has checked it and nobody can have changed it since, false saves that time at each start.</summary>
		public bool Validate = true;

		/// <param name="folder">Where the files are, such as Application.persistentDataPath. It has to be there.</param>
		/// <param name="check">Says which files the game takes, each time that one is read. <c>Signature.Of(key)</c> is one. Null: every file, for modules that come over HTTPS from a server that you trust.</param>
		public Loader(string folder, FileCheck check)
		{
			this.folder = folder ?? throw new ArgumentNullException(nameof(folder));
			this.check = check;
		}

		string Path(string name)
		{
			foreach (char c in name) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) throw new ArgumentException("a name has small letters, digits and -");
			return folder + "/" + name;
		}

		/// <summary>Asks the game about a file and reads the module in it.</summary>
		/// <exception cref="WasmTrap">The game does not take it, or it is no module.</exception>
		public Module Read(string name, int version, byte[] file)
		{
			if (check != null && !check(name, version, file)) Fail.Malformed("the game does not take this file");
			return new Module(file, Validate);
		}

		/// <summary>The newest module of this name from the folder, or null when there is none, or none from this version on that the game takes. Then download it and give it to <see cref="Keep"/>.</summary>
		public Module Find(string name, int version = 0)
		{
			byte[] a = TwoPlaces.Read(Path(name), 0, out int versionA), b = TwoPlaces.Read(Path(name), 1, out int versionB);
			for (int i = 0; i < 2; i++)
			{
				bool first = b == null || a != null && versionA > versionB;
				byte[] file = first ? a : b;
				if (file == null || (first ? versionA : versionB) < version) return null;
				try { return Read(name, first ? versionA : versionB, file); }
				catch (WasmTrap) { if (first) a = null; else b = null; }
			}
			return null;
		}

		/// <summary>Reads the module in a file that was downloaded and keeps the file for the next start, in the place of the one before.
		/// An exception of the file system, such as for a full disk, passes to you; then use <see cref="Read"/>.</summary>
		public Module Keep(string name, int version, byte[] file)
		{
			Module module = Read(name, version, file);
			TwoPlaces.Write(Path(name), version, file);
			return module;
		}
	}
#endif
}
#endif
