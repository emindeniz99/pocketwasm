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
                case "FULL": return isHigh ? 224015 : 230609;
                case "TINY": return isHigh ? 167502 : 172257;
                case "WASM_NO_VALIDATOR": return isHigh ? 8989 : 9279;
                case "WASM_NO_SIMD": return isHigh ? 9720 : 9792;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 515 : 1007;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 3574 : 4214;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 130 : 554;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22257 : 24916;
                case "WASM_NO_GC": return isHigh ? 16358 : 17256;
                case "WASM_NO_MEMORIES": return isHigh ? 954 : 2210;
                case "WASM_NO_PIECES": return isHigh ? 6044 : 7521;
                case "WASM_NO_LOWERED": return isHigh ? 5392 : 6070;
                case "WASM_NO_WASI": return isHigh ? 3034 : 3965;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6553 : 7377;
                case "WASM_NO_SAVED_START": return isHigh ? 1793 : 2796;
                case "WASM_NO_PAUSE": return isHigh ? 30657 : 32969;
                case "WASM_NO_STACKS": return isHigh ? 7111 : 7770;
                case "WASM_NO_JOIN": return isHigh ? 3762 : 5205;
                case "WASM_NO_SERVICES": return isHigh ? 35582 : 36971;
                case "WASM_NO_FILES": return isHigh ? 7803 : 9239;
                case "WASM_NO_TRACES": return isHigh ? 2834 : 4312;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 369 : 1144;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 46995 : 31361;
                case "WASM_NO_URL": return isHigh ? 27952 : 29081;
                case "WASM_NO_HTTP": return isHigh ? 22835 : 24575;
                case "WASM_NO_LOADER": return isHigh ? 4569 : 5304;
                case "WASM_ATOMICS": return isHigh ? 2780 : 1297;
                case "WASM_BROWSER": return isHigh ? 850 : 256;
                case "WASM_SIGNATURES": return isHigh ? 11124 : 7163;
                case "WASM_GUESTS": return isHigh ? 49487 : 51490;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18375 : 21963;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26706 : 25989;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 206604 : 204773;
                case "WASM_FAST_LUA": return isHigh ? 181116 : 178263;
                case "WASM_COMPILED": return isHigh ? 3766 : 10058;
                case "WASM_COMPONENTS": return isHigh ? 95257 : 103125;
                case "WASM_NO_ASYNC": return isHigh ? 19115 : 23530;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
