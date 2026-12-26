#if WASM_SIGNATURES
using System;

namespace WasmCore
{
    /// <summary>Which files a game takes from tools/sign.mjs: those signed with its key, for the name and the version that it asks for. A signed file stays a normal .wasm file.</summary>
    public static class Signature
    {
        /// <summary>For <see cref="Loader"/>. It takes a file or says in a <see cref="WasmTrap"/> why not. No expert has looked at this code yet; test/Attack compares it with OpenSSL and the vectors of others.</summary>
        /// <param name="publicKey">The 32 bytes that <c>tools/sign.mjs new-key</c> prints.</param>
        public static FileCheck Of(byte[] publicKey)
        {
            if (publicKey == null || publicKey.Length != 32)
                throw new ArgumentException("the key has 32 bytes");
            return (name, version, file) =>
            {
                // At the end stand a section "about" with the name and the version, and a section "signature.ed25519" for everything before it: 0, the size, the length of its name, its name, 64 bytes.
                const string label = "signature.ed25519";
                int length = file.Length - (3 + label.Length + 64);
                var r = new Reader(file, Math.Max(length, 0), file.Length);
                if (length < 8 || r.Byte() != 0 || r.U() != 1 + label.Length + 64 || r.Name() != label)
                    Fail.Malformed("the module is not signed");
                var signature = new byte[64];
                Array.Copy(file, r.P, signature, 0, 64);
                if (!Ed25519.Check(publicKey, signature, file, length))
                    Fail.Malformed("the signature is wrong");
                int signed = About(file, out string about);
                if (about != name)
                    Fail.Malformed("the module is signed for another name");
                if (signed != version)
                    Fail.Malformed("the module is signed for version " + signed);
                return true;
            };
        }

        /// <summary>The version that a file says it has, or -1. Nobody has checked it here: give it to <see cref="Loader.Keep"/>, whose check does.</summary>
        public static int VersionOf(byte[] file)
        {
            try
            {
                return About(file, out string name);
            }
            catch (WasmTrap)
            {
                return -1;
            }
        }

        static int About(byte[] file, out string name)
        {
            name = null;
            var r = new Reader(file, Math.Min(8, file.Length), file.Length);
            while (r.P < file.Length)
            {
                int id = r.Byte(),
                    end = r.Count() + r.P;
                if (id == 0 && r.Name() == "about")
                {
                    r.End = end;
                    name = r.Name();
                    return r.U();
                }
                r.P = end;
            }
            return -1;
        }
    }

    /// <summary>Checks signatures of Ed25519 (RFC 8032). It only checks: there is no secret here that time could tell.</summary>
    public static class Ed25519
    {
        // After TweetNaCl by Daniel J. Bernstein and others, which is in the public domain: a number modulo 2^255 - 19 is 16 parts of 16 bits, with room above for sums. Small, and fast enough for one check:
        // some milliseconds. New here: S has to be less than the order of the group, and a key may not be of small order. Left out: the refusal of a key whose number is not less than the prime, as the key is the game's own.

        /// <summary>Whether the signature of 64 bytes is that of the key of 32 bytes for these bytes of the data.</summary>
        public static bool Check(byte[] key, byte[] signature, byte[] data, int length)
        {
            if (key == null || key.Length != 32 || signature == null || signature.Length != 64)
                return false;
            // S < L, or another signature for the same data could be made of this one.
            for (int i = 31; ; i--)
            {
                if (i < 0)
                    return false;
                int s = signature[32 + i],
                    l = Order(i);
                if (s < l)
                    break;
                if (s > l)
                    return false;
            }
            long[][] a = Unpack(key);
            if (a == null)
                return false;
            // Eight times one of the eight points of small order is 0. For such a key, 32 zeros among them, anybody can make signatures: a game that forgot its key would take them.
            var small = (long[][])a.Clone();
            for (int i = 0; i < 3; i++)
                Add(small, small);
            if (Same(small[0], new long[16]))
                return false;
            var sum = new Sha512();
            sum.Add(signature, 0, 32);
            sum.Add(key, 0, 32);
            sum.Add(data, 0, length);
            byte[] h = Reduce(sum.Done()),
                scalar = new byte[32];
            Array.Copy(signature, 32, scalar, 0, 32);
            long[] x = Number(0xc9562d608f25d51a, 0x692cc7609525a7b2, 0xc0a4e231fdd6dc5c, 0x216936d3cd6e53fe),
                y = Number(0x6666666666666658, 0x6666666666666666, 0x6666666666666666, 0x6666666666666666);
            long[][] p = Multiply(a, h),
                q = Multiply(new[] { x, y, One(), Times(x, y) }, scalar);
            Add(p, q);
            byte[] r = Pack(p);
            for (int i = 0; i < 32; i++)
                if (r[i] != signature[i])
                    return false;
            return true;
        }

        // The bytes of L = 2^252 + 27742317777372353535851937790883648493, the lowest first.
        static int Order(int i)
        {
            return i == 31 ? 0x10
                : i > 15 ? 0
                : (int)((i < 8 ? 0x5812631a5cf5d3ed : 0x14def9dea2f79cd6) >> (i & 7) * 8) & 0xFF;
        }

        static long[] Number(ulong a, ulong b, ulong c, ulong d)
        {
            var r = new long[16];
            for (int i = 0; i < 16; i++)
                r[i] = (long)(
                    (
                        i < 4 ? a
                        : i < 8 ? b
                        : i < 12 ? c
                        : d
                    )
                        >> (i & 3) * 16
                    & 0xFFFF
                );
            return r;
        }

        static long[] One()
        {
            return Number(1, 0, 0, 0);
        }

        static void Carry(long[] o)
        {
            for (int i = 0; i < 16; i++)
            {
                o[i] += 1 << 16;
                long c = o[i] >> 16;
                if (i < 15)
                    o[i + 1] += c - 1;
                else
                    o[0] += 38 * (c - 1);
                o[i] -= c << 16;
            }
        }

        static long[] Times(long[] a, long[] b)
        {
            var t = new long[31];
            for (int i = 0; i < 16; i++)
            {
                long x = a[i];
                for (int k = 0; k < 16; k++)
                    t[i + k] += x * b[k];
            }
            var o = new long[16];
            for (int i = 0; i < 16; i++)
                o[i] = i < 15 ? t[i] + 38 * t[i + 16] : t[i];
            Carry(o);
            Carry(o);
            return o;
        }

        static long[] Plus(long[] a, long[] b)
        {
            var o = new long[16];
            for (int i = 0; i < 16; i++)
                o[i] = a[i] + b[i];
            return o;
        }

        static long[] Minus(long[] a, long[] b)
        {
            var o = new long[16];
            for (int i = 0; i < 16; i++)
                o[i] = a[i] - b[i];
            return o;
        }

        // a to the power 2^255 - 21, which is 1 / a, or 2^252 - 3 for a square root.
        static long[] Power(long[] a, bool inverse)
        {
            long[] c = a;
            for (int i = inverse ? 253 : 250; i >= 0; i--)
            {
                c = Times(c, c);
                if (inverse ? i != 2 && i != 4 : i != 1)
                    c = Times(c, a);
            }
            return c;
        }

        static byte[] Bytes(long[] n)
        {
            var t = (long[])n.Clone();
            Carry(t);
            Carry(t);
            Carry(t);
            for (int round = 0; round < 2; round++)
            {
                var m = new long[16];
                m[0] = t[0] - 0xffed;
                for (int i = 1; i < 15; i++)
                {
                    m[i] = t[i] - 0xffff - (m[i - 1] >> 16 & 1);
                    m[i - 1] &= 0xffff;
                }
                m[15] = t[15] - 0x7fff - (m[14] >> 16 & 1);
                bool less = (m[15] >> 16 & 1) != 0;
                m[14] &= 0xffff;
                if (!less)
                    t = m;
            }
            var o = new byte[32];
            for (int i = 0; i < 16; i++)
            {
                o[2 * i] = (byte)t[i];
                o[2 * i + 1] = (byte)(t[i] >> 8);
            }
            return o;
        }

        static bool Same(long[] a, long[] b)
        {
            byte[] x = Bytes(a),
                y = Bytes(b);
            for (int i = 0; i < 32; i++)
                if (x[i] != y[i])
                    return false;
            return true;
        }

        static long[] D()
        {
            return Number(0x75eb4dca135978a3, 0x00700a4d4141d8ab, 0x8cc740797779e898, 0x52036cee2b6ffe73);
        }

        // The point of a key, negated, or null.
        static long[][] Unpack(byte[] key)
        {
            var y = new long[16];
            for (int i = 0; i < 16; i++)
                y[i] = key[2 * i] + ((long)key[2 * i + 1] << 8);
            y[15] &= 0x7fff;
            long[] one = One(),
                square = Times(y, y),
                num = Minus(square, one),
                den = Plus(one, Times(square, D()));
            long[] den2 = Times(den, den),
                den4 = Times(den2, den2),
                den6 = Times(den4, den2);
            long[] t = Power(Times(Times(den6, num), den), false);
            long[] x = Times(Times(Times(Times(t, num), den), den), den);
            if (!Same(Times(Times(x, x), den), num))
                x = Times(x, Number(0xc4ee1b274a0ea0b0, 0x2f431806ad2fe478, 0x2b4d00993dfbd7a7, 0x2b8324804fc1df0b));
            if (!Same(Times(Times(x, x), den), num))
                return null;
            if ((Bytes(x)[0] & 1) == key[31] >> 7)
                x = Minus(new long[16], x);
            return new[] { x, y, one, Times(x, y) };
        }

        static void Add(long[][] p, long[][] q)
        {
            long[] a = Times(Minus(p[1], p[0]), Minus(q[1], q[0])),
                b = Times(Plus(p[0], p[1]), Plus(q[0], q[1]));
            long[] d = D(),
                c = Times(Times(p[3], q[3]), Plus(d, d)),
                e = Times(p[2], q[2]);
            e = Plus(e, e);
            long[] f = Minus(b, a),
                g = Minus(e, c),
                h = Plus(e, c),
                i = Plus(b, a);
            p[0] = Times(f, g);
            p[1] = Times(i, h);
            p[2] = Times(h, g);
            p[3] = Times(f, i);
        }

        static long[][] Multiply(long[][] q, byte[] scalar)
        {
            long[][] p = { new long[16], One(), One(), new long[16] };
            for (int i = 255; i >= 0; i--)
            {
                Add(p, p);
                if ((scalar[i / 8] >> (i & 7) & 1) != 0)
                    Add(p, q);
            }
            return p;
        }

        static byte[] Pack(long[][] p)
        {
            long[] z = Power(p[2], true);
            byte[] r = Bytes(Times(p[1], z));
            r[31] ^= (byte)(Bytes(Times(p[0], z))[0] << 7);
            return r;
        }

        // 64 bytes modulo L.
        static byte[] Reduce(byte[] h)
        {
            var x = new long[64];
            for (int i = 0; i < 64; i++)
                x[i] = h[i];
            for (int i = 63; i >= 32; i--)
            {
                long carry = 0;
                int j = i - 32;
                for (; j < i - 12; j++)
                {
                    x[j] += carry - 16 * x[i] * Order(j - (i - 32));
                    carry = x[j] + 128 >> 8;
                    x[j] -= carry << 8;
                }
                x[j] += carry;
                x[i] = 0;
            }
            long rest = 0;
            for (int j = 0; j < 32; j++)
            {
                x[j] += rest - (x[31] >> 4) * Order(j);
                rest = x[j] >> 8;
                x[j] &= 255;
            }
            for (int j = 0; j < 32; j++)
                x[j] -= rest * Order(j);
            var r = new byte[32];
            for (int i = 0; i < 32; i++)
            {
                if (i < 31)
                    x[i + 1] += x[i] >> 8;
                r[i] = (byte)x[i];
            }
            return r;
        }
    }

    // SHA-512 (FIPS 180-4). That of .NET works through names of classes, which stripping takes away.
    sealed class Sha512
    {
        static readonly ulong[] K =
        {
            0x428a2f98d728ae22,
            0x7137449123ef65cd,
            0xb5c0fbcfec4d3b2f,
            0xe9b5dba58189dbbc,
            0x3956c25bf348b538,
            0x59f111f1b605d019,
            0x923f82a4af194f9b,
            0xab1c5ed5da6d8118,
            0xd807aa98a3030242,
            0x12835b0145706fbe,
            0x243185be4ee4b28c,
            0x550c7dc3d5ffb4e2,
            0x72be5d74f27b896f,
            0x80deb1fe3b1696b1,
            0x9bdc06a725c71235,
            0xc19bf174cf692694,
            0xe49b69c19ef14ad2,
            0xefbe4786384f25e3,
            0x0fc19dc68b8cd5b5,
            0x240ca1cc77ac9c65,
            0x2de92c6f592b0275,
            0x4a7484aa6ea6e483,
            0x5cb0a9dcbd41fbd4,
            0x76f988da831153b5,
            0x983e5152ee66dfab,
            0xa831c66d2db43210,
            0xb00327c898fb213f,
            0xbf597fc7beef0ee4,
            0xc6e00bf33da88fc2,
            0xd5a79147930aa725,
            0x06ca6351e003826f,
            0x142929670a0e6e70,
            0x27b70a8546d22ffc,
            0x2e1b21385c26c926,
            0x4d2c6dfc5ac42aed,
            0x53380d139d95b3df,
            0x650a73548baf63de,
            0x766a0abb3c77b2a8,
            0x81c2c92e47edaee6,
            0x92722c851482353b,
            0xa2bfe8a14cf10364,
            0xa81a664bbc423001,
            0xc24b8b70d0f89791,
            0xc76c51a30654be30,
            0xd192e819d6ef5218,
            0xd69906245565a910,
            0xf40e35855771202a,
            0x106aa07032bbd1b8,
            0x19a4c116b8d2d0c8,
            0x1e376c085141ab53,
            0x2748774cdf8eeb99,
            0x34b0bcb5e19b48a8,
            0x391c0cb3c5c95a63,
            0x4ed8aa4ae3418acb,
            0x5b9cca4f7763e373,
            0x682e6ff3d6b2b8a3,
            0x748f82ee5defb2fc,
            0x78a5636f43172f60,
            0x84c87814a1f0ab72,
            0x8cc702081a6439ec,
            0x90befffa23631e28,
            0xa4506cebde82bde9,
            0xbef9a3f7b2c67915,
            0xc67178f2e372532b,
            0xca273eceea26619c,
            0xd186b8c721c0c207,
            0xeada7dd6cde0eb1e,
            0xf57d4f7fee6ed178,
            0x06f067aa72176fba,
            0x0a637dc5a2c898a6,
            0x113f9804bef90dae,
            0x1b710b35131c471b,
            0x28db77f523047d84,
            0x32caab7b40c72493,
            0x3c9ebe0a15c9bebc,
            0x431d67c49c100d4c,
            0x4cc5d4becb3e42b6,
            0x597f299cfc657e2a,
            0x5fcb6fab3ad6faec,
            0x6c44198c4a475817,
        };

        readonly ulong[] h =
            {
                0x6a09e667f3bcc908,
                0xbb67ae8584caa73b,
                0x3c6ef372fe94f82b,
                0xa54ff53a5f1d36f1,
                0x510e527fade682d1,
                0x9b05688c2b3e6c1f,
                0x1f83d9abfb41bd6b,
                0x5be0cd19137e2179,
            },
            w = new ulong[80];
        readonly byte[] block = new byte[128];
        long length;

        public void Add(byte[] data, int at, int count)
        {
            for (int end = at + count; at < end; )
            {
                int used = (int)(length & 127),
                    n = Math.Min(128 - used, end - at);
                Buffer.BlockCopy(data, at, block, used, n);
                at += n;
                length += n;
                if (used + n == 128)
                    Block();
            }
        }

        public byte[] Done()
        {
            long bits = length * 8;
            var end = new byte[length % 128 < 112 ? 128 - length % 128 : 256 - length % 128];
            end[0] = 0x80;
            for (int i = 0; i < 8; i++)
                end[end.Length - 1 - i] = (byte)(bits >> i * 8);
            Add(end, 0, end.Length);
            var r = new byte[64];
            for (int i = 0; i < 64; i++)
                r[i] = (byte)(h[i >> 3] >> 56 - (i & 7) * 8);
            return r;
        }

        static ulong Turn(ulong x, int n)
        {
            return x >> n | x << 64 - n;
        }

        void Block()
        {
            for (int i = 0; i < 16; i++)
            {
                ulong x = 0;
                for (int k = 0; k < 8; k++)
                    x = x << 8 | block[i * 8 + k];
                w[i] = x;
            }
            for (int i = 16; i < 80; i++)
            {
                ulong x = w[i - 15],
                    y = w[i - 2];
                w[i] = w[i - 16] + (Turn(x, 1) ^ Turn(x, 8) ^ x >> 7) + w[i - 7] + (Turn(y, 19) ^ Turn(y, 61) ^ y >> 6);
            }
            ulong a = h[0],
                b = h[1],
                c = h[2],
                d = h[3],
                e = h[4],
                f = h[5],
                g = h[6],
                last = h[7];
            for (int i = 0; i < 80; i++)
            {
                ulong t = last + (Turn(e, 14) ^ Turn(e, 18) ^ Turn(e, 41)) + (e & f ^ ~e & g) + K[i] + w[i],
                    u = (Turn(a, 28) ^ Turn(a, 34) ^ Turn(a, 39)) + (a & b ^ a & c ^ b & c);
                last = g;
                g = f;
                f = e;
                e = d + t;
                d = c;
                c = b;
                b = a;
                a = t + u;
            }
            h[0] += a;
            h[1] += b;
            h[2] += c;
            h[3] += d;
            h[4] += e;
            h[5] += f;
            h[6] += g;
            h[7] += last;
        }
    }
}
#endif
