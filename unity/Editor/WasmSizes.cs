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
                case "FULL": return isHigh ? 198897 : 203884;
                case "TINY": return isHigh ? 129591 : 139421;
                case "WASM_NO_VALIDATOR": return isHigh ? 10005 : 9276;
                case "WASM_NO_SIMD": return isHigh ? 9188 : 9785;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1017 : 991;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4495 : 4738;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 578 : 689;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22776 : 24636;
                case "WASM_NO_GC": return isHigh ? 16717 : 16965;
                case "WASM_NO_MEMORIES": return isHigh ? 1766 : 2442;
                case "WASM_NO_PIECES": return isHigh ? 4807 : 5136;
                case "WASM_NO_LOWERED": return isHigh ? 2858 : 3805;
                case "WASM_NO_WASI": return isHigh ? 3670 : 3838;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6928 : 7265;
                case "WASM_NO_SAVED_START": return isHigh ? 2357 : 3294;
                case "WASM_NO_PAUSE": return isHigh ? 7848 : 8678;
                case "WASM_NO_STACKS": return isHigh ? 7147 : 7323;
                case "WASM_NO_JOIN": return isHigh ? 5176 : 5276;
                case "WASM_NO_SERVICES": return isHigh ? 14500 : 14601;
                case "WASM_NO_FILES": return isHigh ? 8735 : 7910;
                case "WASM_NO_TRACES": return isHigh ? 3563 : 4496;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 982 : 1098;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25184 : 21122;
                case "WASM_NO_URL": return isHigh ? 6600 : 5844;
                case "WASM_NO_LOADER": return isHigh ? 4996 : 5555;
                case "WASM_ATOMICS": return isHigh ? 2456 : 2250;
                case "WASM_BROWSER": return isHigh ? 480 : 132;
                case "WASM_SIGNATURES": return isHigh ? 9870 : 6731;
                case "WASM_GUESTS": return isHigh ? 47472 : 51302;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18946 : 21337;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 25724 : 26344;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 206523 : 204343;
                case "WASM_FAST_LUA": return isHigh ? 181588 : 175313;
                case "WASM_COMPILED": return isHigh ? 2994 : 9880;
                case "WASM_COMPONENTS": return isHigh ? 93826 : 101301;
                case "WASM_NO_ASYNC": return isHigh ? 18260 : 22973;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
