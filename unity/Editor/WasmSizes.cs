// Written by tools/sizes.py of the repository. Do not edit.
namespace PocketWasm.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 240765 : 249032;
                case "TINY": return isHigh ? 174099 : 178924;
                case "WASM_NO_VALIDATOR": return isHigh ? 12435 : 12837;
                case "WASM_NO_SIMD": return isHigh ? 12227 : 13898;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 522 : 1079;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6867 : 5617;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 654 : 905;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22407 : 23937;
                case "WASM_NO_GC": return isHigh ? 17006 : 18427;
                case "WASM_NO_MEMORIES": return isHigh ? 3039 : 3204;
                case "WASM_NO_PIECES": return isHigh ? 9911 : 10616;
                case "WASM_NO_LOWERED": return isHigh ? 9429 : 8787;
                case "WASM_NO_WASI": return isHigh ? 6638 : 4571;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15441 : 17191;
                case "WASM_NO_SAVED_START": return isHigh ? 8585 : 8091;
                case "WASM_NO_PAUSE": return isHigh ? 37703 : 40320;
                case "WASM_NO_STACKS": return isHigh ? 10091 : 11039;
                case "WASM_NO_JOIN": return isHigh ? 6345 : 6082;
                case "WASM_NO_SERVICES": return isHigh ? 39336 : 43628;
                case "WASM_NO_FILES": return isHigh ? 11587 : 11479;
                case "WASM_NO_TRACES": return isHigh ? 5002 : 5246;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1169 : 1418;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 53801 : 42484;
                case "WASM_NO_URL": return isHigh ? 32107 : 33633;
                case "WASM_NO_HTTP": return isHigh ? 23851 : 25837;
                case "WASM_NO_LOADER": return isHigh ? 8511 : 9267;
                case "WASM_ATOMICS": return isHigh ? 2805 : 1919;
                case "WASM_BROWSER": return isHigh ? 328 : 52;
                case "WASM_SIGNATURES": return isHigh ? 9665 : 6669;
                case "WASM_GUESTS": return isHigh ? 49883 : 56922;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 15447 : 22390;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 30435 : 32662;
                case "WASM_COMPILED": return isHigh ? 2121 : 8970;
                case "WASM_COMPONENTS": return isHigh ? 96113 : 100307;
                case "WASM_NO_ASYNC": return isHigh ? 22387 : 21204;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
