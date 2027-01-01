// Files with signatures of the standard format: signatures PUBLIC OTHER TWO.wasm MANY.wasm SIGNED.wasm...: TWO is signed right and has two names, shop in version 99 and scores in version 3; MANY has 5,000 wrong signatures; each SIGNED is a module "scores" of version 3 that is signed for the key PUBLIC, OTHER is another key; both as wasmsign2 writes them. Ends with 1 when something is wrong.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PocketWasm;

static class Program
{
    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        if (wrong++ < 20)
            Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    static string Ask(byte[] key, string name, int version, byte[] file)
    {
        try
        {
            return StandardSignature.Of(key)(name, version, file) ? "good" : "no";
        }
        catch (WasmTrap e)
        {
            return e.Message;
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    static int Main(string[] a)
    {
        byte[] key = File.ReadAllBytes(a[0]).AsSpan(1).ToArray(),
            other = File.ReadAllBytes(a[1]).AsSpan(1).ToArray();
        var random = new Random(1);
        using (var system = SHA256.Create())
            for (int length = 0; length < 300; length++)
            {
                var data = new byte[length + 3];
                random.NextBytes(data);
                Same(
                    Convert.ToBase64String(Sha256.Of(data, 3, length)),
                    Convert.ToBase64String(system.ComputeHash(data, 3, length)),
                    "SHA-256 of " + length + " bytes"
                );
            }
        byte[] two = File.ReadAllBytes(a[2]);
        Same(Ask(key, "shop", 99, two), "the module has two names", "two names, asked for the first");
        Same(Ask(key, "scores", 3, two), "the module has two names", "two names, asked for the second");
        Same(
            Ask(key, "scores", 3, File.ReadAllBytes(a[3])),
            "the module has too many signatures",
            "5,000 wrong signatures"
        );
        for (int i = 4; i < a.Length; i++)
        {
            string of = Path.GetFileName(a[i]) + " ";
            byte[] file = File.ReadAllBytes(a[i]);
            new Module(file);
            int content = 9,
                size = 0;
            for (int shift = 0; ; shift += 7)
            {
                size |= (file[content] & 127) << shift;
                if (file[content++] < 128)
                    break;
            }
            content += size;
            Same(Ask(key, "scores", 3, file), "good", of);
            Same(Ask(other, "scores", 3, file), "the signature is wrong", of + "with another key");
            Same(Ask(key, "score", 3, file), "the module is signed for another name", of + "with another name");
            Same(Ask(key, "shop", 99, file), "the module is signed for another name", of + "with the name that it had");
            Same(Ask(key, "scores", 4, file), "the module is signed for version 3", of + "with another version");
            // Each change of one bit, and each shorter or longer file, is refused in the way that Loader knows.
            for (int round = 0; round < 2000; round++)
            {
                var bad = (byte[])file.Clone();
                int at = round < 1000 ? 8 + round / 8 : random.Next(8, file.Length),
                    bit = round < 1000 ? round % 8 : random.Next(8);
                bad[at] ^= (byte)(1 << bit);
                string said = Ask(key, "scores", 3, bad);
                tests++;
                // Nobody signs the section itself: the name of a key and signatures that are passed over can change, and the core reads none of it. What comes behind may not.
                if (said == "good" && at >= content || said.EndsWith("Exception", StringComparison.Ordinal))
                    Same(said, "refused", of + "with bit " + bit + " of byte " + at + " changed");
            }
            for (int length = 0; length < Math.Min(file.Length, 400); length++)
                Same(
                    (
                        Ask(key, "scores", 3, file.AsSpan(0, length).ToArray()) is string x
                        && x != "good"
                        && !x.EndsWith("Exception", StringComparison.Ordinal)
                    ).ToString(),
                    "True",
                    of + "cut to " + length + " bytes"
                );
            var more = new byte[file.Length + 3];
            file.CopyTo(more, 0);
            more[file.Length + 1] = 1;
            Same(Ask(key, "scores", 3, more), "the signature is wrong", of + "with a section more");
        }
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
