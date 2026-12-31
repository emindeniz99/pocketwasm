// A downloaded program that uses files: files SCORES.wasm WASI.wasm FILES.wasm FOLDER.
using System;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static int Main(string[] a)
    {
        // All three can come as downloads.
        Module program = new Module(File.ReadAllBytes(a[0])),
            wasi = new Module(File.ReadAllBytes(a[1])),
            files = new Module(File.ReadAllBytes(a[2]));
        string folder = Path.Combine(a[3], "scores");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(a[3], "secret.txt"), "of the game");
        string said = "";
        foreach (string round in new[] { "Ada 120", "Grace 340", "Alan 90", "Edsger 200" })
        {
            said = "";
            var services = new Services
            {
                Files = files,
                Arguments = ("scores " + round).Split(' '),
                Folder = folder, // all that the program sees
                MaxBytes = 100000, // all that it may fill
                Write = (stream, bytes) => said += Encoding.UTF8.GetString(bytes),
            };
            int code = Services.Run(
                services.Start(program, wasi, limits: new Limits { Fuel = 50000000, Bytes = 16 << 20 })
            );
            services.Close();
            Console.WriteLine(round + " (ends with " + code + ")\n" + said);
        }
        return said == "340 Grace\n200 Edsger\n120 Ada\noutside the folder: Capabilities insufficient (os error 76)\n"
            ? 0
            : 1;
    }
}
