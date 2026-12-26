// plugins/languages/Bridge.cs for a module that tools/lower has made: its arrays are in its memory.
using System;
using System.Runtime.InteropServices;
using System.Text;
namespace WasmCore.Languages
{
    public sealed class Bridge
    {
        readonly Instance helper;
        public static Instance Of_;
        public Bridge(Store store) { helper = new Instance(new Module(Convert.FromBase64String("AGFzbQEAAAABBQFgAXAAAwIBAAQEAXAAAQcQAgV0YWJsZQEABGhvbGQAAAoKAQgAQQAgACYACw==")), null, store); }
        public Function Of(long reference) { helper.Function("hold").Call(reference); return ((Table)helper.Export("table"))[0]; }
        public string Text(Call c, long array, int from, int count, bool bytes = false)
        {
            if (count < 0) throw new WasmTrap(TrapKind.Trap, "a length below zero");
            int p = (int)array, n = c.Memory.ReadInt(p + 5);
            if (from < 0 || from > n - count) throw new WasmTrap(TrapKind.Trap, "out of bounds array access");
            JsStrings.Room(c, count);
            if (bytes) { var said = new StringBuilder(); foreach (byte b in c.Memory.Read(p + 9 + from, count)) said.Append((char)b); return said.ToString(); }
            return new string(MemoryMarshal.Cast<byte, char>(c.Memory.Read(p + 9 + from * 2, count * 2)));
        }
        public Held List(string[] texts) { long a = Of_.Call("lower.array", 2, texts.Length, 2); Of_.Call("lower.hold", a); return helper.Store.Hold(a); }
        public void Write(long array, int to, string text)
        {
            int p = (int)array;
            if (to < 0 || to > Of_.Memory.ReadInt(p + 5) - text.Length) throw new WasmTrap(TrapKind.Trap, "out of bounds array access");
            Of_.Memory.Write(p + 9 + to * 2, MemoryMarshal.AsBytes(text.AsSpan()));
        }
    }
}
