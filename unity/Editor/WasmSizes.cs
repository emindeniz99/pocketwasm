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
                case "FULL": return isHigh ? 178253 : 184137;
                case "TINY": return isHigh ? 107041 : 116649;
                case "WASM_NO_VALIDATOR": return isHigh ? 10396 : 10304;
                case "WASM_NO_SIMD": return isHigh ? 9574 : 9999;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 897 : 2154;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5707 : 5772;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 1113 : 1536;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24455 : 24767;
                case "WASM_NO_GC": return isHigh ? 17676 : 16946;
                case "WASM_NO_MEMORIES": return isHigh ? 2691 : 3675;
                case "WASM_NO_PIECES": return isHigh ? 1698 : 2022;
                case "WASM_NO_WASI": return isHigh ? 6057 : 5960;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7420 : 6627;
                case "WASM_NO_SAVED_START": return isHigh ? 2022 : 3658;
                case "WASM_NO_PAUSE": return isHigh ? 6728 : 7317;
                case "WASM_NO_STACKS": return isHigh ? 7246 : 7918;
                case "WASM_NO_JOIN": return isHigh ? 6556 : 6552;
                case "WASM_NO_SERVICES": return isHigh ? 9225 : 8710;
                case "WASM_NO_TRACES": return isHigh ? 4523 : 5354;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20783 : 14441;
                case "WASM_NO_URL": return isHigh ? 4851 : 4196;
                case "WASM_NO_LOADER": return isHigh ? 3846 : 5154;
                case "WASM_ATOMICS": return isHigh ? 3467 : 5318;
                case "WASM_SIGNATURES": return isHigh ? 12279 : 9715;
                case "WASM_COMPONENTS": return isHigh ? 93213 : 97957;
                case "WASM_NO_ASYNC": return isHigh ? 18461 : 22248;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
