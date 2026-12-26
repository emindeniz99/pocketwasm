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
                case "FULL": return isHigh ? 194611 : 200200;
                case "TINY": return isHigh ? 122706 : 130236;
                case "WASM_NO_VALIDATOR": return isHigh ? 12777 : 9233;
                case "WASM_NO_SIMD": return isHigh ? 11628 : 9783;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 519 : 192;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4930 : 3741;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 593 : 21;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24336 : 23854;
                case "WASM_NO_GC": return isHigh ? 19396 : 19093;
                case "WASM_NO_MEMORIES": return isHigh ? 1846 : 2150;
                case "WASM_NO_PIECES": return isHigh ? 2138 : 1051;
                case "WASM_NO_WASI": return isHigh ? 5279 : 3872;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7284 : 5256;
                case "WASM_NO_SAVED_START": return isHigh ? 3006 : 1749;
                case "WASM_NO_PAUSE": return isHigh ? 6417 : 5776;
                case "WASM_NO_STACKS": return isHigh ? 8328 : 6333;
                case "WASM_NO_JOIN": return isHigh ? 5849 : 4446;
                case "WASM_NO_SERVICES": return isHigh ? 24704 : 23808;
                case "WASM_NO_TRACES": return isHigh ? 3733 : 3283;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21391 : 17103;
                case "WASM_NO_URL": return isHigh ? 3478 : 3198;
                case "WASM_NO_LOADER": return isHigh ? 3643 : 3355;
                case "WASM_ATOMICS": return isHigh ? 2263 : 3779;
                case "WASM_SIGNATURES": return isHigh ? 8886 : 6380;
                case "WASM_COMPONENTS": return isHigh ? 92660 : 99613;
                case "WASM_NO_ASYNC": return isHigh ? 20508 : 21216;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
