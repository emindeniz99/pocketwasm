// The program words.* as components of WASI 0.2: languagecomponents WASI2.wasm WORDS.txt FILE.wasm... Prints for each file what it costs, and ends with 1 when one says something else than WORDS.txt.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    static int Main(string[] a)
    {
        int wrong = 0;
        string want = File.ReadAllText(a[1]);
        byte[] plugin = File.ReadAllBytes(a[0]);
        for (int i = 2; i < a.Length; i++)
        {
            byte[] file = File.ReadAllBytes(a[i]);
            var said = new StringBuilder();
            var services = new Services
            {
                Files = FileSystem(),
                Arguments = new[] { "words" },
                Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
            };
            var watch = Stopwatch.StartNew();
            double read = 0,
                start = 0;
            string end = "ok";
            ComponentInstance program = null;
            try
            {
                var one = new ComponentFile(file);
                var wasi = new[] { new ComponentFile(plugin) };
                read = watch.Elapsed.TotalMilliseconds;
                try
                {
                    program = ComponentInstance.Start(services, one, wasi);
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Unlinkable)
                {
                    // Python names sockets, which a game does not give, and does not use them.
                    end = "ok, but " + e.Message;
                    program = ComponentInstance.Start(
                        services,
                        one,
                        wasi,
                        new ComponentImports { MissingFunctionsTrap = true }
                    );
                }
                start = watch.Elapsed.TotalMilliseconds - read;
                if (program.RunProgram() != 0)
                    end = "FAILED: it ends with an error";
            }
            catch (WasmTrap e)
            {
                end = "FAILED: " + e.Kind + " " + e.Message;
            }
            double run = watch.Elapsed.TotalMilliseconds - read - start;
            services.Close();
            if (said.ToString() != want && end.StartsWith("ok", StringComparison.Ordinal))
                end = "FAILED: it says " + said;
            if (!end.StartsWith("ok", StringComparison.Ordinal))
                wrong++;
            Console.WriteLine(
                Path.GetFileName(a[i])
                    + "\t"
                    + file.Length
                    + " bytes\tread "
                    + read.ToString("F0")
                    + "\tstart "
                    + start.ToString("F0")
                    + "\trun "
                    + run.ToString("F0")
                    + " ms\t"
                    + (program == null ? 0 : program.Store.BytesUsed / 1024)
                    + " KB\t"
                    + end
            );
        }
        return wrong == 0 ? 0 : 1;
    }
}
