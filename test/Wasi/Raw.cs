using System;
using System.IO;
using System.Runtime.InteropServices;

// The bytes of a file that Services has open: it lets nobody in who asks .NET.
static class Raw
{
    public static byte[] Read(string path)
    {
        int f = open(path, 0),
            n = 0;
        var b = new byte[new FileInfo(path).Length];
        for (int r; n < b.Length; n += r)
        {
            var part = new byte[Math.Min(1 << 16, b.Length - n)];
            if ((r = (int)read(f, part, (IntPtr)part.Length)) <= 0)
                break;
            Array.Copy(part, 0, b, n, r);
        }
        close(f);
        return b;
    }

    // Makes a symbolic link at path, for which Mono has no function. False when the disk has none: Android's shared storage, where the files of an app are.
    public static bool Link(string path, string target)
    {
        if (symlink(target, path) == 0)
            return true;
        int error = Marshal.GetLastWin32Error();
#if UNITY_ANDROID && !UNITY_EDITOR
        // EPERM, EACCES, which a Moto with Android 14 gives, ENOSYS and EOPNOTSUPP.
        if (error == 1 || error == 13 || error == 38 || error == 95)
            return false;
#endif
        throw new IOException("no link " + path + ": error " + error + " of the system");
    }

    // An app on iOS has the system's functions in itself.
#if UNITY_IOS && !UNITY_EDITOR
    const string System_ = "__Internal";
#else
    const string System_ = "libc";
#endif

    [DllImport(System_)]
    static extern int open(string path, int how);

    [DllImport(System_)]
    static extern IntPtr read(int file, byte[] to, IntPtr length);

    [DllImport(System_)]
    static extern int close(int file);

    [DllImport(System_, SetLastError = true)]
    static extern int symlink(string target, string path);
}
