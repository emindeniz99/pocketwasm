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
                case "FULL": return isHigh ? 181448 : 189412;
                case "TINY": return isHigh ? 110056 : 118948;
                case "WASM_NO_VALIDATOR": return isHigh ? 10967 : 12291;
                case "WASM_NO_SIMD": return isHigh ? 10011 : 12567;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1064 : 651;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5993 : 6389;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 440 : 821;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24389 : 25642;
                case "WASM_NO_GC": return isHigh ? 17778 : 19187;
                case "WASM_NO_MEMORIES": return isHigh ? 2534 : 3544;
                case "WASM_NO_PIECES": return isHigh ? 1598 : 3104;
                case "WASM_NO_WASI": return isHigh ? 7109 : 7606;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7692 : 10111;
                case "WASM_NO_SAVED_START": return isHigh ? 3184 : 4290;
                case "WASM_NO_PAUSE": return isHigh ? 7300 : 9845;
                case "WASM_NO_STACKS": return isHigh ? 7323 : 9640;
                case "WASM_NO_JOIN": return isHigh ? 7100 : 8191;
                case "WASM_NO_SERVICES": return isHigh ? 10913 : 12253;
                case "WASM_NO_TRACES": return isHigh ? 4688 : 6751;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20646 : 18036;
                case "WASM_NO_URL": return isHigh ? 4918 : 6421;
                case "WASM_NO_LOADER": return isHigh ? 4492 : 5881;
                case "WASM_LOWERED": return isHigh ? 5446 : 5828;
                case "WASM_ATOMICS": return isHigh ? 4490 : 4302;
                case "WASM_BROWSER": return isHigh ? 605 : 88;
                case "WASM_SIGNATURES": return isHigh ? 11862 : 6735;
                case "WASM_GUESTS": return isHigh ? 40127 : 44205;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 9616 : 10431;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 24899 : 27238;
                case "WASM_COMPONENTS": return isHigh ? 94707 : 97916;
                case "WASM_NO_ASYNC": return isHigh ? 20547 : 23798;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
