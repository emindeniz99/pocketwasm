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
                case "FULL": return isHigh ? 242775 : 250943;
                case "TINY": return isHigh ? 175640 : 181314;
                case "WASM_NO_VALIDATOR": return isHigh ? 12839 : 12264;
                case "WASM_NO_SIMD": return isHigh ? 12911 : 13558;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 509 : 1199;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6155 : 5432;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 374 : 784;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23061 : 24002;
                case "WASM_NO_GC": return isHigh ? 18049 : 19123;
                case "WASM_NO_MEMORIES": return isHigh ? 2282 : 2364;
                case "WASM_NO_PIECES": return isHigh ? 10457 : 10844;
                case "WASM_NO_LOWERED": return isHigh ? 8791 : 8264;
                case "WASM_NO_WASI": return isHigh ? 6671 : 3949;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15910 : 17628;
                case "WASM_NO_SAVED_START": return isHigh ? 7728 : 8129;
                case "WASM_NO_PAUSE": return isHigh ? 37878 : 40110;
                case "WASM_NO_STACKS": return isHigh ? 10796 : 10026;
                case "WASM_NO_JOIN": return isHigh ? 5778 : 5616;
                case "WASM_NO_SERVICES": return isHigh ? 39671 : 42722;
                case "WASM_NO_FILES": return isHigh ? 11936 : 11481;
                case "WASM_NO_TRACES": return isHigh ? 5299 : 4832;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1106 : 1260;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 55529 : 44363;
                case "WASM_NO_URL": return isHigh ? 32661 : 32752;
                case "WASM_NO_HTTP": return isHigh ? 23649 : 25585;
                case "WASM_NO_LOADER": return isHigh ? 7452 : 8278;
                case "WASM_ATOMICS": return isHigh ? 2628 : 2153;
                case "WASM_BROWSER": return isHigh ? 458 : 680;
                case "WASM_SIGNATURES": return isHigh ? 9140 : 6179;
                case "WASM_GUESTS": return isHigh ? 51388 : 57725;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 15694 : 22472;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 31686 : 33655;
                case "WASM_COMPILED": return isHigh ? 2714 : 7565;
                case "WASM_COMPONENTS": return isHigh ? 95175 : 101529;
                case "WASM_NO_ASYNC": return isHigh ? 20840 : 22285;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
