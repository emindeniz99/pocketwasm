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
                case "FULL": return isHigh ? 222688 : 227621;
                case "TINY": return isHigh ? 164201 : 169781;
                case "WASM_NO_VALIDATOR": return isHigh ? 10884 : 10148;
                case "WASM_NO_SIMD": return isHigh ? 10761 : 9658;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 555 : 360;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5105 : 4305;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 443 : 610;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23427 : 23235;
                case "WASM_NO_GC": return isHigh ? 17815 : 17219;
                case "WASM_NO_MEMORIES": return isHigh ? 2079 : 2000;
                case "WASM_NO_PIECES": return isHigh ? 5139 : 4765;
                case "WASM_NO_LOWERED": return isHigh ? 4374 : 3949;
                case "WASM_NO_WASI": return isHigh ? 4419 : 4095;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8121 : 6871;
                case "WASM_NO_SAVED_START": return isHigh ? 2926 : 2255;
                case "WASM_NO_PAUSE": return isHigh ? 30926 : 31830;
                case "WASM_NO_STACKS": return isHigh ? 7478 : 6557;
                case "WASM_NO_JOIN": return isHigh ? 5159 : 4311;
                case "WASM_NO_SERVICES": return isHigh ? 37550 : 36901;
                case "WASM_NO_FILES": return isHigh ? 9655 : 8372;
                case "WASM_NO_TRACES": return isHigh ? 4643 : 4186;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 809 : 1602;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 48604 : 30955;
                case "WASM_NO_URL": return isHigh ? 29872 : 29047;
                case "WASM_NO_HTTP": return isHigh ? 23786 : 24145;
                case "WASM_NO_LOADER": return isHigh ? 5394 : 5521;
                case "WASM_ATOMICS": return isHigh ? 2623 : 3202;
                case "WASM_BROWSER": return isHigh ? 3 : 467;
                case "WASM_SIGNATURES": return isHigh ? 9171 : 6425;
                case "WASM_GUESTS": return isHigh ? 48273 : 52393;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18519 : 20770;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26423 : 25938;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 209287 : 205060;
                case "WASM_FAST_LUA": return isHigh ? 181934 : 178102;
                case "WASM_COMPILED": return isHigh ? 1863 : 9346;
                case "WASM_COMPONENTS": return isHigh ? 94333 : 104384;
                case "WASM_NO_ASYNC": return isHigh ? 19506 : 22786;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
