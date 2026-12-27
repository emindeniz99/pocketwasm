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
                case "FULL": return isHigh ? 191438 : 195646;
                case "TINY": return isHigh ? 106589 : 114185;
                case "WASM_NO_VALIDATOR": return isHigh ? 12944 : 12830;
                case "WASM_NO_SIMD": return isHigh ? 12828 : 12896;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 777 : 1311;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6283 : 5122;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 909 : 275;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23810 : 24145;
                case "WASM_NO_GC": return isHigh ? 18221 : 18832;
                case "WASM_NO_MEMORIES": return isHigh ? 3066 : 2560;
                case "WASM_NO_PIECES": return isHigh ? 1820 : 946;
                case "WASM_NO_WASI": return isHigh ? 7400 : 4842;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 10656 : 9140;
                case "WASM_NO_SAVED_START": return isHigh ? 3630 : 2980;
                case "WASM_NO_PAUSE": return isHigh ? 11213 : 11860;
                case "WASM_NO_STACKS": return isHigh ? 9472 : 8717;
                case "WASM_NO_JOIN": return isHigh ? 9312 : 7407;
                case "WASM_NO_SERVICES": return isHigh ? 15940 : 16288;
                case "WASM_NO_FILES": return isHigh ? 11717 : 11465;
                case "WASM_NO_TRACES": return isHigh ? 6288 : 5957;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25753 : 20986;
                case "WASM_NO_URL": return isHigh ? 8122 : 7355;
                case "WASM_NO_LOADER": return isHigh ? 7636 : 6389;
                case "WASM_LOWERED": return isHigh ? 5728 : 6350;
                case "WASM_ATOMICS": return isHigh ? 2476 : 3220;
                case "WASM_BROWSER": return isHigh ? 519 : 131;
                case "WASM_SIGNATURES": return isHigh ? 8398 : 6203;
                case "WASM_GUESTS": return isHigh ? 43590 : 51144;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 13589 : 18375;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27141 : 28115;
                case "WASM_COMPONENTS": return isHigh ? 92906 : 97015;
                case "WASM_NO_ASYNC": return isHigh ? 21498 : 21657;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
