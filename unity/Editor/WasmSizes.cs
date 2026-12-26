// Written by tools/sizes.py of the repository. Do not edit.
namespace WasmCore.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 193942 : 199883;
                case "TINY": return isHigh ? 121243 : 130183;
                case "WASM_NO_VALIDATOR": return isHigh ? 11802 : 11635;
                case "WASM_NO_SIMD": return isHigh ? 12297 : 10726;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1373 : 689;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5389 : 3691;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 831 : 640;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24142 : 25186;
                case "WASM_NO_GC": return isHigh ? 19245 : 20271;
                case "WASM_NO_MEMORIES": return isHigh ? 2450 : 1627;
                case "WASM_NO_PIECES": return isHigh ? 1725 : 2369;
                case "WASM_NO_WASI": return isHigh ? 5125 : 4633;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8210 : 6371;
                case "WASM_NO_SAVED_START": return isHigh ? 2386 : 3613;
                case "WASM_NO_PAUSE": return isHigh ? 6783 : 6408;
                case "WASM_NO_STACKS": return isHigh ? 7879 : 7584;
                case "WASM_NO_JOIN": return isHigh ? 7439 : 4362;
                case "WASM_NO_SERVICES": return isHigh ? 25031 : 25238;
                case "WASM_NO_TRACES": return isHigh ? 3943 : 4863;
                case "WASM_NO_URL": return isHigh ? 4632 : 3926;
                case "WASM_NO_LOADER": return isHigh ? 3895 : 3576;
                case "WASM_LOWERED": return isHigh ? 5288 : 7384;
                case "WASM_ATOMICS": return isHigh ? 2508 : 3299;
                case "WASM_SIGNATURES": return isHigh ? 8868 : 5674;
                case "WASM_COMPONENTS": return isHigh ? 91441 : 96923;
                case "WASM_NO_ASYNC": return isHigh ? 21179 : 20720;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
