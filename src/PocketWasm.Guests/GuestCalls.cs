#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
using System;

namespace PocketWasm.Generated
{
    /// <summary>For generated code: the functions that a compiled guest offers, by their number. Their values lie as the canonical ABI of the Component Model says.</summary>
    public sealed class GuestCalls
    {
        readonly Instance guest;
        readonly GuestMemory memory;
        readonly string[] names;
        readonly Function[] functions,
            ends;
        readonly long[][] arguments;
        readonly long[] one = new long[1];

        /// <summary>list: a line for each function, its name, a blank, and the registers. canLack: a function that is not there is an error when somebody calls it, and not now. types: as GuestMemory.Know has them, or null for an interface that others wrote.</summary>
        public GuestCalls(Instance guest, GuestHost host, string at, string list, string types, bool canLack)
        {
            this.guest = guest;
            if (types != null)
                GuestShapes.Check(guest.Module, at, types, true);
            // Not the one for the functions that the game gives: the guest can call the game while the game calls it.
            memory = new GuestMemory(host ?? new GuestHost());
            names = list.Split('\n');
            functions = new Function[names.Length];
            ends = new Function[names.Length];
            arguments = new long[names.Length][];
            for (int i = 0; i < names.Length; i++)
            {
                string[] line = names[i].Split(' ');
                string signature = line[1],
                    name = (at.Length > 0 ? at + "#" : "") + line[0];
                names[i] = name;
                var f = guest.Export(name) as Function;
                if (f == null && canLack)
                    continue;
                if (f == null || f.Signature != signature)
                    Fail.Unlinkable(
                        "the guest offers no "
                            + name
                            + (
                                f == null
                                    ? ""
                                    : " as the game knows it: its registers are " + f.Signature + ", not " + signature
                            )
                    );
                functions[i] = f;
                line = signature.Split(':');
                arguments[i] = new long[line[0].Length];
                var end = guest.Export("cabi_post_" + name) as Function;
                if (end != null && end.Signature != line[1] + ":")
                    Fail.Unlinkable("the guest's cabi_post_" + name + " has other registers");
                ends[i] = end;
            }
        }

        public bool Has(int member)
        {
            return functions[member] != null;
        }

        /// <summary>The registers for the arguments of a call that begins.</summary>
        public long[] Begin(int member, out GuestMemory m)
        {
            if (functions[member] == null)
                throw new NotSupportedException("the guest offers no " + names[member]);
            m = memory;
            m.Enter(guest);
            return arguments[member];
        }

        /// <summary>Calls it. What comes back is the result, or its place.</summary>
        public long Call(int member)
        {
            functions[member].Call(arguments[member], one);
            return one[0];
        }

        /// <summary>C# has read the result, so the guest can have its room again.</summary>
        public void End(int member, long result)
        {
            if (ends[member] != null)
            {
                one[0] = result;
                ends[member].Call(one, null);
            }
        }
    }
}
#endif
