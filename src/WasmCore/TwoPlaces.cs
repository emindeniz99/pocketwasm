#if WASM_LOADER || !WASM_NO_SNAPSHOTS
using System;
using System.IO;

namespace WasmCore
{
	// A file that is there whole or not at all. It has two places, path.0 and path.1. A new one goes to the free place, and then the other one is deleted. So when the game ends in between, one of the two is whole.
	// Behind the bytes stand their version and the sum of all bytes before: a file that was not written to its end has another one.
	static class TwoPlaces
	{
		public static byte[] Read(string path, int place, out int version)
		{
			version = 0;
			path += "." + place;
			if (!File.Exists(path)) return null;
			byte[] b = File.ReadAllBytes(path);
			int length = b.Length - 8;
			if (length < 0 || BitConverter.ToInt32(b, length + 4) != Reader.Sum(b, length + 4)) return null;
			version = BitConverter.ToInt32(b, length);
			Array.Resize(ref b, length);
			return b;
		}

		public static void Write(string path, int version, byte[] file)
		{
			var b = new byte[file.Length + 8];
			file.CopyTo(b, 0);
			BitConverter.GetBytes(version).CopyTo(b, file.Length);
			BitConverter.GetBytes(Reader.Sum(b, file.Length + 4)).CopyTo(b, file.Length + 4);
			// Over a broken file, or the older of two: both are there only when the game ended before the last line of this function.
			int place = Read(path, 0, out int versionA) == null || Read(path, 1, out int versionB) != null && versionA < versionB ? 0 : 1;
			File.WriteAllBytes(path + "." + place, b);
			File.Delete(path + "." + (1 - place));
		}
	}
}
#endif
