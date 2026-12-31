using System;
using System.IO;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Scripts
{
    /// <summary>Texts as UTF-8 for script engines. JavaScript cuts a text anywhere, also in the middle of an emoji, and C# holds such a half character too. The UTF-8 of .NET makes a question mark of it without a word; here it becomes three bytes and comes back.</summary>
    public static class Utf8
    {
        static bool IsHalf(string s, int i)
        {
            return char.IsSurrogate(s[i])
                && !(char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                && !(char.IsLowSurrogate(s[i]) && i > 0 && char.IsHighSurrogate(s[i - 1]));
        }

        public static byte[] Bytes(string s)
        {
            int i = 0;
            while (i < s.Length && !IsHalf(s, i))
                i++;
            if (i == s.Length)
                return Encoding.UTF8.GetBytes(s);
            var r = new MemoryStream();
            for (int from = 0; ; i++)
            {
                if (i < s.Length && !IsHalf(s, i))
                    continue;
                byte[] part = Encoding.UTF8.GetBytes(s.Substring(from, i - from));
                r.Write(part, 0, part.Length);
                if (i == s.Length)
                    return r.ToArray();
                r.WriteByte((byte)(0xE0 | s[i] >> 12));
                r.WriteByte((byte)(0x80 | s[i] >> 6 & 63));
                r.WriteByte((byte)(0x80 | s[i] & 63));
                from = i + 1;
            }
        }

        public static string Text(ReadOnlySpan<byte> bytes)
        {
            byte[] b = bytes.ToArray();
            StringBuilder r = null;
            int from = 0;
            for (int i = 0; i + 2 < b.Length; i++)
            {
                // In UTF-8 nothing else has these first two bytes.
                if (b[i] != 0xED || b[i + 1] < 0xA0)
                    continue;
                r = r ?? new StringBuilder();
                r.Append(Encoding.UTF8.GetString(b, from, i - from))
                    .Append((char)(0xD000 | (b[i + 1] & 63) << 6 | b[i + 2] & 63));
                from = i + 3;
                i += 2;
            }
            return r == null
                ? Encoding.UTF8.GetString(b)
                : r.Append(Encoding.UTF8.GetString(b, from, b.Length - from)).ToString();
        }
    }
}
