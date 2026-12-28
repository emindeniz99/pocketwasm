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
                case "FULL": return isHigh ? 200831 : 205405;
                case "TINY": return isHigh ? 132403 : 142864;
                case "WASM_NO_VALIDATOR": return isHigh ? 9870 : 8963;
                case "WASM_NO_SIMD": return isHigh ? 10062 : 9109;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 407 : 646;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4049 : 3292;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 355 : 480;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22594 : 22654;
                case "WASM_NO_GC": return isHigh ? 15979 : 14422;
                case "WASM_NO_MEMORIES": return isHigh ? 1879 : 1799;
                case "WASM_NO_PIECES": return isHigh ? 6687 : 6830;
                case "WASM_NO_LOWERED": return isHigh ? 4792 : 5115;
                case "WASM_NO_WASI": return isHigh ? 3738 : 2421;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6627 : 6432;
                case "WASM_NO_SAVED_START": return isHigh ? 2868 : 2020;
                case "WASM_NO_PAUSE": return isHigh ? 8957 : 8197;
                case "WASM_NO_STACKS": return isHigh ? 7483 : 6869;
                case "WASM_NO_JOIN": return isHigh ? 5765 : 4873;
                case "WASM_NO_SERVICES": return isHigh ? 12748 : 11997;
                case "WASM_NO_FILES": return isHigh ? 8394 : 7428;
                case "WASM_NO_TRACES": return isHigh ? 3464 : 3274;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 677 : 408;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 24724 : 18443;
                case "WASM_NO_URL": return isHigh ? 5316 : 4630;
                case "WASM_NO_LOADER": return isHigh ? 4503 : 4674;
                case "WASM_ATOMICS": return isHigh ? 1965 : 2161;
                case "WASM_BROWSER": return isHigh ? 152 : 426;
                case "WASM_SIGNATURES": return isHigh ? 10562 : 9899;
                case "WASM_GUESTS": return isHigh ? 47899 : 52019;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18932 : 19878;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26273 : 25711;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 206121 : 201737;
                case "WASM_FAST_LUA": return isHigh ? 179785 : 172710;
                case "WASM_COMPILED": return isHigh ? 4183 : 12648;
                case "WASM_COMPONENTS": return isHigh ? 94613 : 103271;
                case "WASM_NO_ASYNC": return isHigh ? 18416 : 24253;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
