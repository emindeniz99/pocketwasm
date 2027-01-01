#if WASM_SIGNATURES
using System;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm
{
    /// <summary>
    /// Which files a game takes that are signed in the format of github.com/WebAssembly/tool-conventions, Signatures.md, as wasmsign2 0.3 and sign.mjs beside this file write it. The signature is the first section, so other tools can check the same file.
    /// The name and the version of the module, which the format does not have, stand in a section "about" that is signed with the rest, as tools/sign.mjs writes it too.
    /// </summary>
    public static class StandardSignature
    {
        /// <summary>For <see cref="Loader"/>. It takes a file or says in a <see cref="WasmTrap"/> why not. Only a signature of Ed25519 for the whole file counts: others, such as those of SLH-DSA and those for a part of the file, are passed over.</summary>
        /// <param name="publicKey">The 32 bytes of the key. A file of wasmsign2 has one byte more in front, 1.</param>
        public static FileCheck Of(byte[] publicKey)
        {
            if (publicKey == null || publicKey.Length != 32)
                throw new ArgumentException("the key has 32 bytes");
            return (name, version, file) =>
            {
                int at = 8;
                Check(file.Length > 8 && file[at++] == 0, "the module is not signed");
                int end = Number(file, ref at, file.Length) + at;
                Check(
                    end <= file.Length && end > at && Text(file, ref at, end) == "signature",
                    "the module is not signed"
                );
                Check(
                    end - at > 3 && file[at] == 1 && file[at + 1] == 1 && file[at + 2] == 1,
                    "the signature is of another version"
                );
                byte[] whole = Sha256.Of(file, end, file.Length - end);
                bool good = false;
                int tried = 0;
                at += 3;
                for (int sets = Number(file, ref at, end); sets > 0 && !good; sets--)
                {
                    int setEnd = Part(file, ref at, end),
                        hashes = Number(file, ref at, setEnd),
                        first = at;
                    Check(hashes > 0 && hashes <= 64 && setEnd - at >= hashes * 32, "the signature is damaged");
                    at += hashes * 32;
                    // The last hash is that of everything. The signature is for all of them.
                    bool all = true;
                    for (int i = 0; i < 32; i++)
                        all &= file[at - 32 + i] == whole[i];
                    var signed = new byte[10 + hashes * 32];
                    Encoding.ASCII.GetBytes("wasmsig").CopyTo(signed, 0);
                    signed[7] = signed[8] = signed[9] = 1;
                    Array.Copy(file, first, signed, 10, hashes * 32);
                    int signatures = Number(file, ref at, setEnd);
                    Check(signatures <= 64, "the signature is damaged");
                    for (; signatures > 0; signatures--)
                    {
                        int oneEnd = Part(file, ref at, setEnd);
                        at = Part(file, ref at, oneEnd); // the name of the key
                        Check(at < oneEnd, "the signature is damaged");
                        int kind = file[at++],
                            length = Number(file, ref at, oneEnd);
                        if (all && !good && kind == 1 && length == 64 && oneEnd - at == 64)
                        {
                            // Each costs as much as the right one, and a file that nobody signed can bring thousands.
                            Check(++tried <= 64, "the module has too many signatures");
                            var signature = new byte[64];
                            Array.Copy(file, at, signature, 0, 64);
                            good = Ed25519.Check(publicKey, signature, signed, signed.Length);
                        }
                        at = oneEnd;
                    }
                    at = setEnd;
                }
                Check(good, "the signature is wrong");

                // Signed from here on. A second name was there before the signer gave his, and nobody knows which is his.
                string signedName = null;
                int signedVersion = 0;
                for (at = end; at < file.Length; )
                {
                    int id = file[at++],
                        sectionEnd = Part(file, ref at, file.Length);
                    if (id == 0 && Text(file, ref at, sectionEnd) == "about")
                    {
                        Check(signedName == null, "the module has two names");
                        signedName = Text(file, ref at, sectionEnd);
                        signedVersion = Number(file, ref at, sectionEnd);
                    }
                    at = sectionEnd;
                }
                Check(signedName != null, "the module is signed without a name and a version");
                Check(signedName == name, "the module is signed for another name");
                Check(signedVersion == version, "the module is signed for version " + signedVersion);
                return true;
            };
        }

        static void Check(bool good, string message)
        {
            if (!good)
                throw new WasmTrap(TrapKind.Malformed, message);
        }

        // A length and so many bytes: gives where they end, and at is where they begin.
        static int Part(byte[] file, ref int at, int end)
        {
            int length = Number(file, ref at, end);
            Check(length <= end - at, "the signature is damaged");
            return at + length;
        }

        static string Text(byte[] file, ref int at, int end)
        {
            int to = Part(file, ref at, end),
                from = at;
            at = to;
            return Encoding.UTF8.GetString(file, from, to - from);
        }

        static int Number(byte[] file, ref int at, int end)
        {
            int r = 0;
            for (int shift = 0; ; shift += 7)
            {
                Check(at < end && shift < 28, "the signature is damaged");
                int b = file[at++];
                r |= (b & 127) << shift;
                if (b < 128)
                    return r;
            }
        }
    }

    /// <summary>SHA-256 (FIPS 180-4). .NET's own class would bring its cryptography into the game.</summary>
    public static class Sha256
    {
        // The first 32 bits behind the point of the third roots of the first 64 primes, and in h below of the square roots of the first 8. Nobody changes them.
        static readonly uint[] K =
        {
            0x428a2f98,
            0x71374491,
            0xb5c0fbcf,
            0xe9b5dba5,
            0x3956c25b,
            0x59f111f1,
            0x923f82a4,
            0xab1c5ed5,
            0xd807aa98,
            0x12835b01,
            0x243185be,
            0x550c7dc3,
            0x72be5d74,
            0x80deb1fe,
            0x9bdc06a7,
            0xc19bf174,
            0xe49b69c1,
            0xefbe4786,
            0x0fc19dc6,
            0x240ca1cc,
            0x2de92c6f,
            0x4a7484aa,
            0x5cb0a9dc,
            0x76f988da,
            0x983e5152,
            0xa831c66d,
            0xb00327c8,
            0xbf597fc7,
            0xc6e00bf3,
            0xd5a79147,
            0x06ca6351,
            0x14292967,
            0x27b70a85,
            0x2e1b2138,
            0x4d2c6dfc,
            0x53380d13,
            0x650a7354,
            0x766a0abb,
            0x81c2c92e,
            0x92722c85,
            0xa2bfe8a1,
            0xa81a664b,
            0xc24b8b70,
            0xc76c51a3,
            0xd192e819,
            0xd6990624,
            0xf40e3585,
            0x106aa070,
            0x19a4c116,
            0x1e376c08,
            0x2748774c,
            0x34b0bcb5,
            0x391c0cb3,
            0x4ed8aa4a,
            0x5b9cca4f,
            0x682e6ff3,
            0x748f82ee,
            0x78a5636f,
            0x84c87814,
            0x8cc70208,
            0x90befffa,
            0xa4506ceb,
            0xbef9a3f7,
            0xc67178f2,
        };

        /// <summary>The hash of a part of an array, 32 bytes.</summary>
        public static byte[] Of(byte[] data, int from, int length)
        {
            uint[] k = K,
                h =  { 0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19 };
            // The data, a bit, zeros, and the length in bits.
            var end = new byte[length % 64 < 56 ? 64 : 128];
            int rest = length % 64;
            Array.Copy(data, from + length - rest, end, 0, rest);
            end[rest] = 128;
            for (int i = 0; i < 8; i++)
                end[end.Length - 1 - i] = (byte)((long)length * 8 >> i * 8);
            var w = new uint[64];
            for (int at = 0; at < length - rest; at += 64)
                Block(data, from + at, k, h, w);
            for (int at = 0; at < end.Length; at += 64)
                Block(end, at, k, h, w);
            var r = new byte[32];
            for (int i = 0; i < 32; i++)
                r[i] = (byte)(h[i >> 2] >> 24 - (i & 3) * 8);
            return r;
        }

        static void Block(byte[] data, int at, uint[] k, uint[] h, uint[] w)
        {
            for (int i = 0; i < 16; i++)
                w[i] = (uint)(
                    data[at + i * 4] << 24
                    | data[at + i * 4 + 1] << 16
                    | data[at + i * 4 + 2] << 8
                    | data[at + i * 4 + 3]
                );
            for (int i = 16; i < 64; i++)
                w[i] =
                    w[i - 16]
                    + w[i - 7]
                    + (Turn(w[i - 15], 7) ^ Turn(w[i - 15], 18) ^ w[i - 15] >> 3)
                    + (Turn(w[i - 2], 17) ^ Turn(w[i - 2], 19) ^ w[i - 2] >> 10);
            uint a = h[0],
                b = h[1],
                c = h[2],
                d = h[3],
                e = h[4],
                f = h[5],
                g = h[6],
                j = h[7];
            for (int i = 0; i < 64; i++)
            {
                uint x = j + (Turn(e, 6) ^ Turn(e, 11) ^ Turn(e, 25)) + (e & f ^ ~e & g) + k[i] + w[i],
                    y = (Turn(a, 2) ^ Turn(a, 13) ^ Turn(a, 22)) + (a & b ^ a & c ^ b & c);
                j = g;
                g = f;
                f = e;
                e = d + x;
                d = c;
                c = b;
                b = a;
                a = x + y;
            }
            h[0] += a;
            h[1] += b;
            h[2] += c;
            h[3] += d;
            h[4] += e;
            h[5] += f;
            h[6] += g;
            h[7] += j;
        }

        static uint Turn(uint x, int by)
        {
            return x >> by | x << 32 - by;
        }
    }
}
#endif
