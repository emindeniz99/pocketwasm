using System;
using PocketWasm;

namespace Tests
{
    static class Checks
    {
        public static int Count,
            Wrong;

        public static void Is(bool good, string what)
        {
            Count++;
            if (good)
                return;
            Wrong++;
            Console.WriteLine("WRONG " + what);
        }

        public static void Same(object is_, object should, string what)
        {
            Is(Equals(is_, should), what + ": " + is_ + ", should be " + should);
        }

        public static Exception Fails(Action f)
        {
            try
            {
                f();
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        // The kind and a part of the message.
        public static void Traps(TrapKind kind, string message, Action f, string what)
        {
            Exception e = Fails(f);
            Is(
                e is WasmTrap trap && trap.Kind == kind && e.Message.Contains(message),
                what + ": " + (e == null ? "no trap" : e.GetType().Name + ", " + e.Message)
            );
        }
    }
}
