#if WASM_PROFILE
namespace WasmCore
{
    // Which functions are worth compiling: play the game with this, and give the list to to-csharp.
    public sealed partial class Store
    {
        Function counted;
        long before;

        void Count(Function f, long left)
        {
            if (counted != null)
                counted.Steps += before - left;
            counted = f;
            before = left;
            if (f != null)
                f.Steps += 10;
        }
    }

    public sealed partial class Instance
    {
        /// <summary>For each function that ran interpreted a line: its number in the module, and about how many steps ran in it.</summary>
        public string Profile()
        {
            var r = new System.Text.StringBuilder();
            for (int i = Module.Imported[0]; i < Items[0].Length; i++)
            {
                long n = ((Function)Items[0][i]).Steps;
                if (n > 0)
                    r.Append(i).Append(' ').Append(n).Append('\n');
            }
            return r.ToString();
        }
    }
}
#endif
