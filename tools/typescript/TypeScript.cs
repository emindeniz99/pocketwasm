#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
#nullable disable
using System;
using System.Text;

namespace PocketWasm
{
    /// <summary>
    /// Takes the types out of a script in TypeScript, so that an engine for JavaScript runs it. typescript.wasm does the work, and each line and each column stays where it is.
    /// <para>It takes types away and checks none. An editor for code does that, with the files that Unity writes: docs/script-host.md.</para>
    /// </summary>
    public sealed class TypeScript
    {
        readonly Module module;

        /// <param name="file">The bytes of typescript.wasm.</param>
        public TypeScript(byte[] file)
        {
            module = new Module(file);
        }

        /// <summary>The script in JavaScript.</summary>
        /// <param name="name">For the place of a mistake, such as "shop".</param>
        /// <exception cref="ScriptError">The text is no TypeScript, or has something that is more than a type, such as an enum. A line for each mistake: "shop:3:7: what to do".</exception>
        public string Strip(string text, string name)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            // A new one each time, because it gives no memory back. A script of 130 KB takes 20 million steps and 5 MB.
            var one = new Instance(
                module,
                new Imports(),
                new Store(new Limits { Fuel = 100000000 + bytes.Length * 10000L, Bytes = 256 << 20 })
            );
            int at = (int)one.Call("room", bytes.Length);
            one.Memory.Write(at, bytes);
            bool isWrong;
            try
            {
                isWrong = one.Call("strip", at, bytes.Length) != 0;
            }
            catch (WasmTrap e)
            {
                throw new ScriptError(name + ":1:1: the types cannot be taken away: " + e.Message, "", e);
            }
            string said = Encoding.UTF8.GetString(one.Memory.Read((int)one.Call("text"), (int)one.Call("length")));
            if (isWrong)
                throw new ScriptError(name + ":" + said.TrimEnd('\n').Replace("\n", "\n" + name + ":"));
            return said;
        }

        /// <summary>Whether a file of this name holds a script in TypeScript, and no types alone.</summary>
        public static bool Is(string name)
        {
            if (name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return name.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                && !name.EndsWith(".d.ts", StringComparison.OrdinalIgnoreCase);
        }
    }
}
#endif
