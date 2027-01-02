// A trial, no part of PocketWasm: the same door as Sockets.cs with ALL, over the functions of the system and without System.Net.Sockets. For Linux and Android as it stands. iOS has other numbers, which are in the comments and were not tried.
// Nothing here makes a socket that does not block, because fcntl has arguments that .NET cannot give on ARM64 of Apple. So each call says "do not wait", and a thread waits for "connect".
#if LIBC
namespace Connections
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Threading;
    using PocketWasm;

    public sealed class Sockets
    {
        const string C = "libc.so.6"; // "libc" on Android, "__Internal" on iOS

        [DllImport(C, SetLastError = true)]
        static extern int socket(int family, int kind, int protocol);

        [DllImport(C, SetLastError = true)]
        static extern int connect(int s, byte[] address, int length);

        [DllImport(C, SetLastError = true)]
        static extern int bind(int s, byte[] address, int length);

        [DllImport(C, SetLastError = true)]
        static extern int listen(int s, int backlog);

        [DllImport(C, SetLastError = true)]
        static extern int accept(int s, byte[] address, ref int length);

        [DllImport(C, SetLastError = true)]
        static extern int getsockname(int s, byte[] address, ref int length);

        [DllImport(C, SetLastError = true)]
        static extern int getpeername(int s, byte[] address, ref int length);

        [DllImport(C, SetLastError = true)]
        static extern IntPtr sendto(int s, byte[] bytes, IntPtr length, int flags, byte[] address, int addressLength);

        [DllImport(C, SetLastError = true)]
        static extern IntPtr recvfrom(
            int s,
            byte[] bytes,
            IntPtr length,
            int flags,
            byte[] address,
            ref int addressLength
        );

        [DllImport(C, SetLastError = true)]
        static extern int shutdown(int s, int how);

        [DllImport(C, SetLastError = true)]
        static extern int close(int s);

        [DllImport(C, SetLastError = true)]
        static extern int poll(byte[] one, IntPtr count, int timeout);

        [DllImport(C, SetLastError = true)]
        static extern int setsockopt(int s, int level, int name, ref int value, int length);

        [DllImport(C, SetLastError = true)]
        static extern int getsockopt(int s, int level, int name, ref int value, ref int length);

        const int NotNow = -1,
            DoNotWait = 0x40, // iOS: 0x80
            NoSignal = 0x4000, // iOS: the option SO_NOSIGPIPE, 0x1022
            Peek = 2,
            Six = 10; // iOS: 30, and the address has its length in the first byte

        // The errors of Linux, and those of .NET, which are those of Windows. iOS has other numbers from 35 on.
        static readonly int[] Errors =
        {
            13,
            10013,
            22,
            10022,
            98,
            10048,
            99,
            10049,
            100,
            10050,
            101,
            10051,
            103,
            10053,
            104,
            10054,
            32,
            10054,
            105,
            10055,
            106,
            10056,
            107,
            10057,
            110,
            10060,
            111,
            10061,
            113,
            10065,
            90,
            10040,
            92,
            10042,
            95,
            10045,
            97,
            10047,
        };

        sealed class One
        {
            public int File;
            public bool IsSix;

            // 0 no thread connects, 1 one does, 2 it is done; then an error.
            public volatile int Connecting,
                Error;
        }

        readonly List<One> open = new List<One>();
#if !NO_NAMES
        readonly List<Names> names = new List<Names>();

        [DllImport(C)]
        static extern int getaddrinfo(byte[] name, IntPtr service, byte[] hints, out IntPtr first);

        [DllImport(C)]
        static extern void freeaddrinfo(IntPtr first);

        // Dns of .NET would do it too, and brings as much into a game as the class Socket: with it this whole door is no smaller than Sockets.cs.
        sealed class Names
        {
            public string Name;
            public volatile byte[] All;

            public void Ask()
            {
                var hints = new byte[48];
                hints[8] = 1;
                var bytes = new byte[0];
                if (
                    getaddrinfo(System.Text.Encoding.UTF8.GetBytes(Name + "\0"), IntPtr.Zero, hints, out IntPtr first)
                    == 0
                )
                {
                    // 64 bits. On Android and iOS the address stands at 32 and not at 24.
                    for (IntPtr at = first; at != IntPtr.Zero; at = Marshal.ReadIntPtr(at, 40))
                    {
                        bool isSix = Marshal.ReadInt32(at, 4) == Six;
                        int from = bytes.Length,
                            length = isSix ? 16 : 4;
                        Array.Resize(ref bytes, from + 3 + length + (isSix ? 4 : 0));
                        bytes[from] = (byte)(bytes.Length - from - 1);
                        Marshal.Copy(Marshal.ReadIntPtr(at, 24) + (isSix ? 8 : 4), bytes, from + 3, length);
                    }
                    freeaddrinfo(first);
                }
                All = bytes;
            }
        }
#endif

        readonly byte[] piece = new byte[16384],
            address = new byte[28];

        static int Put<T>(List<T> list, T one)
            where T : class
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == null)
                {
                    list[i] = one;
                    return i + 1;
                }
            list.Add(one);
            return list.Count;
        }

        static T Find<T>(List<T> list, int number)
            where T : class
        {
            T r = number > 0 && number <= list.Count ? list[number - 1] : null;
            return r ?? throw new WasmTrap(TrapKind.Trap, "no connection has this number");
        }

        static int Wrong()
        {
            int e = Marshal.GetLastWin32Error();
            for (int i = 0; i < Errors.Length; i += 2)
                if (Errors[i] == e)
                    return -Errors[i + 1];
            return e == 11 || e == 115 || e == 4 ? NotNow : -e;
        }

        static int Result(long r)
        {
            return r < 0 ? Wrong() : (int)r;
        }

        // The door's 6 or 22 bytes as the system's sockaddr, and back.
        static byte[] To(ReadOnlySpan<byte> a)
        {
            if (a.Length == 0)
                return null;
            if (a.Length != 6 && a.Length != 22)
                throw new WasmTrap(TrapKind.Trap, "an address has 6 or 22 bytes");
            var r = new byte[a.Length == 6 ? 16 : 28];
            r[0] = (byte)(a.Length == 6 ? 2 : Six);
            a.Slice(0, 2).CopyTo(new Span<byte>(r, 2, 2));
            if (a.Length == 6)
                a.Slice(2).CopyTo(new Span<byte>(r, 4, 4));
            else
            {
                a.Slice(2, 16).CopyTo(new Span<byte>(r, 8, 16));
                for (int i = 0; i < 4; i++)
                    r[24 + i] = a[21 - i];
            }
            return r;
        }

        int From(Call c, int into)
        {
            bool isSix = address[0] == Six;
            var r = new byte[isSix ? 22 : 6];
            r[0] = address[2];
            r[1] = address[3];
            Array.Copy(address, isSix ? 8 : 4, r, 2, isSix ? 16 : 4);
            for (int i = 0; isSix && i < 4; i++)
                r[21 - i] = address[24 + i];
            c.Memory.Write(into, r);
            return r.Length;
        }

        int Receive(One s, int count, int flags, bool wantsAddress)
        {
            int length = address.Length;
            return Result(
                (long)recvfrom(
                    s.File,
                    piece,
                    (IntPtr)Math.Min(count, piece.Length),
                    DoNotWait | flags,
                    wantsAddress ? address : null,
                    ref length
                )
            );
        }

        bool Poll(One s, int what)
        {
            var one = new byte[8];
            for (int i = 0; i < 4; i++)
                one[i] = (byte)(s.File >> 8 * i);
            one[4] = (byte)(what == 1 ? 1 : 4);
            return poll(one, (IntPtr)1, 0) > 0;
        }

        delegate int Work(One s, Call c);

        void Add(Imports to, string name, string signature, Work work)
        {
            to.Add("sockets", name, signature, c => work(Find(open, c.Int(0)), c));
        }

        static int Set(int s, int level, int name, int value)
        {
            return setsockopt(s, level, name, ref value, 4);
        }

        int New(int file, bool isSix)
        {
            return Put(open, new One { File = file, IsSix = isSix });
        }

        public Imports AddTo(Imports to)
        {
            to.Add("sockets", "open", "ii:i", c =>
            {
                bool isSix = c.Int(1) == 6;
                int s = socket(isSix ? Six : 2, c.Int(0), 0);
                if (s < 0)
                    return Wrong();
                if (c.Int(0) == 1)
                    Set(s, 6, 1, 1);
                return New(s, isSix);
            });
            Add(to, "connect", "iii:i", (s, c) =>
            {
                byte[] at = To(c.Bytes(1));
                s.Connecting = 1;
                var t = new Thread(() =>
                {
                    s.Error = connect(s.File, at, at.Length) < 0 ? Wrong() : 0;
                    s.Connecting = 2;
                });
                t.IsBackground = true;
                t.Start();
                return NotNow;
            });
            Add(to, "ready", "ii:i", (s, c) =>
            {
                if (s.Connecting == 1)
                    return 0;
                if (s.Error != 0)
                    return s.Error;
                return Poll(s, c.Int(1)) ? 1 : 0;
            });
            Add(to, "send", "iii:i", (s, c) =>
            {
                int count = Math.Min(c.Int(2), piece.Length);
                c.Memory.Read(c.Int(1), count).CopyTo(piece);
                return Result((long)sendto(s.File, piece, (IntPtr)count, DoNotWait | NoSignal, null, 0));
            });
            Add(to, "receive", "iii:i", (s, c) =>
            {
                int count = Receive(s, c.Int(2), 0, false);
                if (count > 0)
                    c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(piece, 0, count));
                return count;
            });
            Add(to, "shutdown", "ii:i", (s, c) => Result(shutdown(s.File, c.Int(1))));
            Add(to, "close", "i:i", (s, c) =>
            {
                open[c.Int(0) - 1] = null;
                return Result(close(s.File));
            });
#if !NO_NAMES
            to.Add("sockets", "lookup", "ii:i", c =>
            {
                var one = new Names { Name = c.Text(0) };
                var t = new Thread(one.Ask);
                t.IsBackground = true;
                t.Start();
                return Put(names, one);
            });
            to.Add("sockets", "addresses", "iii:i", c =>
            {
                Names one = Find(names, c.Int(0));
                byte[] all = one.All;
                if (all == null)
                    return NotNow;
                names[c.Int(0) - 1] = null;
                if (all.Length == 0)
                    return -11001;
                if (all.Length <= c.Int(2))
                    c.Memory.Write(c.Int(1), all);
                return all.Length;
            });
#endif
            Add(to, "bind", "iii:i", (s, c) =>
            {
                byte[] at = To(c.Bytes(1));
                return Result(bind(s.File, at, at.Length));
            });
            Add(to, "listen", "ii:i", (s, c) => Result(listen(s.File, c.Int(1))));
            Add(to, "accept", "i:i", (s, c) =>
            {
                int length = address.Length;
                if (!Poll(s, 1))
                    return NotNow;
                int one = accept(s.File, address, ref length);
                if (one < 0)
                    return Wrong();
                Set(one, 6, 1, 1);
                return New(one, s.IsSix);
            });
            Add(to, "address", "iii:i", (s, c) =>
            {
                int length = address.Length;
                return
                    (
                        c.Int(1) == 0
                            ? getsockname(s.File, address, ref length)
                            : getpeername(s.File, address, ref length)
                    ) < 0
                    ? Wrong()
                    : From(c, c.Int(2));
            });
            // Options by numbers of the door, for those of the systems differ: 1 keep-alive, 2 its idle time, 3 interval, 4 count, 5 hops, 6 and 7 the buffers.
            Add(to, "get", "ii:i", (s, c) =>
            {
                int value = 0,
                    length = 4;
                Option(s, c.Int(1), out int level, out int name);
                return getsockopt(s.File, level, name, ref value, ref length) < 0 ? Wrong() : value;
            });
            Add(to, "set", "iii:i", (s, c) =>
            {
                Option(s, c.Int(1), out int level, out int name);
                return Result(Set(s.File, level, name, c.Int(2)));
            });
            Add(to, "sendTo", "iiiii:i", (s, c) =>
            {
                if (c.Int(2) > piece.Length)
                    return -10040;
                c.Bytes(1).CopyTo(piece);
                byte[] at = To(c.Bytes(3));
                return Result(
                    (long)sendto(s.File, piece, (IntPtr)c.Int(2), DoNotWait | NoSignal, at, at == null ? 0 : at.Length)
                );
            });
            Add(to, "receiveFrom", "iiii:i", (s, c) =>
            {
                int count = Receive(s, c.Int(2), 0, true);
                if (count >= 0)
                {
                    c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(piece, 0, count));
                    From(c, c.Int(3));
                }
                return count;
            });
            return to;
        }

        static void Option(One s, int which, out int level, out int name)
        {
            level =
                which == 5 ? (s.IsSix ? 41 : 0)
                : which > 1 && which < 5 ? 6
                : 1;
            name =
                which == 1 ? 9
                : which == 2 ? 4
                : which == 3 ? 5
                : which == 4 ? 6
                : which == 5 ? (s.IsSix ? 16 : 2)
                : which == 6 ? 7
                : 8;
        }
    }
}
#endif
