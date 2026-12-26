#if !WASM_NO_LOADER || !WASM_NO_SNAPSHOTS
using System;
using System.IO;

namespace WasmCore
{
	// A file that is there whole or not at all. It has two places, path.0 and path.1. A new one goes to the free place, and when it is on the disk the other one is deleted. So when the game ends in between, or the battery dies, one of the two is whole.
	// Behind the bytes stand their version, a mark of whoever wrote them, and the sum of all bytes before: a file that was not written to its end has another one.
	static class TwoPlaces
	{
		public delegate bool Takes(int version, int mark, byte[] file);

		const int Tail = 12;

		// One thread of a game at a time. For another process of the same game see Write.
		static readonly object turn = new object();

		// Null when there is no whole file, or none that this game may read just now, because a virus scanner or a backup has it.
		static byte[] Read(string path, int place, out int version, out int mark)
		{
			version = mark = 0;
			byte[] b;
			try
			{
				path += "." + place;
				if (!File.Exists(path)) return null;
				b = File.ReadAllBytes(path);
			}
			catch (Exception e) when (IsOfFiles(e)) { return null; }
			int length = b.Length - Tail;
			if (length < 0 || BitConverter.ToInt32(b, length + 8) != Reader.Sum(b, length + 8)) return null;
			version = BitConverter.ToInt32(b, length); mark = BitConverter.ToInt32(b, length + 4);
			Array.Resize(ref b, length);
			return b;
		}

		public static bool IsOfFiles(Exception e) { return e is IOException || e is UnauthorizedAccessException; }

		// The newest file that the caller takes, or null. takes gets the version and the bytes.
		public static byte[] Find(string path, Takes takes) { lock (turn) return Find(path, takes, out int place); }

		static byte[] Find(string path, Takes takes, out int place)
		{
			byte[] a = Read(path, 0, out int versionA, out int markA), b = Read(path, 1, out int versionB, out int markB);
			for (int i = 0; i < 2; i++)
			{
				place = b == null || a != null && versionA > versionB ? 0 : 1;
				byte[] file = place == 0 ? a : b;
				if (file == null) break;
				if (takes(place == 0 ? versionA : versionB, place == 0 ? markA : markB, file)) return file;
				if (place == 0) a = null; else b = null;
			}
			place = -1;
			return null;
		}

		// Never over the file that takes would find. An IOException when another process writes this file now.
		public static void Write(string path, int version, int mark, byte[] file, Takes takes)
		{
			var b = new byte[file.Length + Tail];
			file.CopyTo(b, 0);
			BitConverter.GetBytes(version).CopyTo(b, file.Length);
			BitConverter.GetBytes(mark).CopyTo(b, file.Length + 4);
			BitConverter.GetBytes(Reader.Sum(b, file.Length + 8)).CopyTo(b, file.Length + 8);
			lock (turn)
				using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
				{
					Find(path, takes, out int good);
					int place = good == 0 ? 1 : 0;
					using (var to = new FileStream(path + "." + place, FileMode.Create, FileAccess.Write, FileShare.None, 1))
					{
						to.Write(b, 0, b.Length);
						// To the disk, and not only to the system: else the other file could be gone before this one is there.
						to.Flush(true);
					}
					File.Delete(path + "." + (1 - place));
				}
		}
	}
}
#endif
