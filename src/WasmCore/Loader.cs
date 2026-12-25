#if WASM_LOADER
using System;
using System.IO;

namespace WasmCore
{
	/// <summary>Takes modules that a game downloaded: checks who signed them, for what name and version, and keeps them in a folder. It does not download, because each game has its own way to do that.
	/// tools/sign.mjs signs a module on the machine that builds it. A signed file stays a normal .wasm file.</summary>
	public sealed class Loader
	{
		readonly byte[] key;
		readonly string folder;

		/// <summary>Whether the validator checks a signed module too. When the machine that signs has checked it, this saves that time at each start.</summary>
		public bool Check = true;

		/// <param name="publicKey">The 32 bytes that <c>tools/sign.mjs new-key</c> prints. Only modules with a signature of that key are taken.</param>
		/// <param name="folder">Where modules are kept, such as a folder below Application.persistentDataPath.</param>
		public Loader(byte[] publicKey, string folder)
		{
			if (publicKey == null || publicKey.Length != 32) throw new ArgumentException("the key has 32 bytes");
			key = publicKey; this.folder = folder ?? throw new ArgumentNullException(nameof(folder));
		}

		string Path(string name)
		{
			foreach (char c in name) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) throw new ArgumentException("a name has small letters, digits and -");
			return System.IO.Path.Combine(folder, name + ".wasm");
		}

		/// <summary>Checks a file and reads the module in it.</summary>
		/// <param name="name">The name that it has to be signed for, so that nobody can give one module for another.</param>
		/// <param name="version">The lowest version to take, so that nobody can give an old one with a mistake that the new one has not.</param>
		/// <exception cref="WasmTrap">The file is damaged, or of another key, name or version.</exception>
		public Module Read(string name, byte[] file, int version = 0)
		{
			// At the end stand a section "about" with the name and version, and a section "signature" for everything before it: 0, the size, the length of its name, its name, 64 bytes.
			const string label = "signature";
			int length = file.Length - (3 + label.Length + 64);
			var r = new Reader(file, Math.Max(length, 0), file.Length);
			if (length < 8 || r.Byte() != 0 || r.U() != 1 + label.Length + 64 || r.Name() != label) Fail.Malformed("the module is not signed");
			var signature = new byte[64];
			Array.Copy(file, r.P, signature, 0, 64);
			if (!Ed25519.Check(key, signature, file, length)) Fail.Malformed("the signature is wrong");
			string about = null;
			r = new Reader(file, 8, length);
			while (r.P < length)
			{
				int id = r.Byte(), end = r.Count() + r.P;
				if (id == 0 && r.Name() == "about") { r.End = end; about = r.Name(); r.End = length; }
				r.P = end;
			}
			int space = about == null ? -1 : about.LastIndexOf(' ');
			if (space < 0 || about.Substring(0, space) != name) Fail.Malformed("the module is signed for another name");
			if (int.Parse(about.Substring(space + 1)) < version) Fail.Malformed("the module is too old");
			return new Module(file, Check);
		}

		/// <summary>The module of this name from the folder, or null when it is not there, too old or damaged. Then download it and give it to <see cref="Keep"/>.</summary>
		public Module Find(string name, int version = 0)
		{
			string path = Path(name);
			if (!File.Exists(path)) return null;
			try { return Read(name, File.ReadAllBytes(path), version); }
			catch (WasmTrap) { return null; }
		}

		/// <summary>Checks a file that was downloaded, keeps it for the next start and reads the module in it. An exception of the file system, such as for a full disk, passes to you; then use <see cref="Read"/>.</summary>
		public Module Keep(string name, byte[] file, int version = 0)
		{
			string path = Path(name), part = path + ".part";
			Module module = Read(name, file, version);
			Directory.CreateDirectory(folder);
			// Written beside and then moved, so that no half file stands there when the game ends meanwhile.
			File.WriteAllBytes(part, file);
			if (File.Exists(path)) File.Delete(path);
			File.Move(part, path);
			return module;
		}
	}
}
#endif
