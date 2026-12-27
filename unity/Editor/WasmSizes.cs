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
                case "FULL": return isHigh ? 194131 : 200410;
                case "TINY": return isHigh ? 119460 : 127653;
                case "WASM_NO_VALIDATOR": return isHigh ? 12261 : 9920;
                case "WASM_NO_SIMD": return isHigh ? 12301 : 10197;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 107 : 179;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4911 : 4018;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 70 : 404;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23322 : 24326;
                case "WASM_NO_GC": return isHigh ? 17978 : 19522;
                case "WASM_NO_MEMORIES": return isHigh ? 1516 : 2456;
                case "WASM_NO_PIECES": return isHigh ? 967 : 452;
                case "WASM_NO_WASI": return isHigh ? 5309 : 4710;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8106 : 5968;
                case "WASM_NO_SAVED_START": return isHigh ? 2504 : 2341;
                case "WASM_NO_PAUSE": return isHigh ? 8914 : 9279;
                case "WASM_NO_STACKS": return isHigh ? 8375 : 6964;
                case "WASM_NO_JOIN": return isHigh ? 6813 : 4912;
                case "WASM_NO_SERVICES": return isHigh ? 14648 : 16473;
                case "WASM_NO_FILES": return isHigh ? 10167 : 8517;
                case "WASM_NO_TRACES": return isHigh ? 3892 : 4656;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26760 : 24573;
                case "WASM_NO_URL": return isHigh ? 6878 : 5823;
                case "WASM_NO_LOADER": return isHigh ? 5853 : 4991;
                case "WASM_LOWERED": return isHigh ? 4010 : 5223;
                case "WASM_ATOMICS": return isHigh ? 2723 : 3753;
                case "WASM_BROWSER": return isHigh ? 625 : 346;
                case "WASM_SIGNATURES": return isHigh ? 9171 : 6442;
                case "WASM_GUESTS": return isHigh ? 39867 : 50308;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 9556 : 15781;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26982 : 29641;
                case "WASM_COMPONENTS": return isHigh ? 93933 : 99363;
                case "WASM_NO_ASYNC": return isHigh ? 20341 : 21835;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
