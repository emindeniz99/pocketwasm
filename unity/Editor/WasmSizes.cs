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
                case "FULL": return isHigh ? 179053 : 184171;
                case "TINY": return isHigh ? 107701 : 116614;
                case "WASM_NO_VALIDATOR": return isHigh ? 11069 : 9634;
                case "WASM_NO_SIMD": return isHigh ? 9929 : 9085;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1358 : 958;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5673 : 4962;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 1346 : 396;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 25335 : 24205;
                case "WASM_NO_GC": return isHigh ? 17497 : 15972;
                case "WASM_NO_MEMORIES": return isHigh ? 2921 : 3284;
                case "WASM_NO_PIECES": return isHigh ? 2092 : 2505;
                case "WASM_NO_WASI": return isHigh ? 6842 : 5299;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7731 : 7019;
                case "WASM_NO_SAVED_START": return isHigh ? 2921 : 2985;
                case "WASM_NO_PAUSE": return isHigh ? 7651 : 7887;
                case "WASM_NO_STACKS": return isHigh ? 8014 : 8098;
                case "WASM_NO_JOIN": return isHigh ? 6656 : 5724;
                case "WASM_NO_SERVICES": return isHigh ? 9146 : 7910;
                case "WASM_NO_TRACES": return isHigh ? 5266 : 6136;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20216 : 14541;
                case "WASM_NO_URL": return isHigh ? 5254 : 4074;
                case "WASM_NO_LOADER": return isHigh ? 4876 : 4712;
                case "WASM_ATOMICS": return isHigh ? 3203 : 5390;
                case "WASM_SIGNATURES": return isHigh ? 11299 : 10065;
                case "WASM_COMPONENTS": return isHigh ? 93771 : 99127;
                case "WASM_NO_ASYNC": return isHigh ? 19510 : 23181;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
