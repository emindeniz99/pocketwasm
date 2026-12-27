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
                case "FULL": return isHigh ? 194978 : 201362;
                case "TINY": return isHigh ? 121999 : 130411;
                case "WASM_NO_VALIDATOR": return isHigh ? 11556 : 10497;
                case "WASM_NO_SIMD": return isHigh ? 11228 : 10267;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 519 : 886;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5046 : 3826;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 354 : 552;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24013 : 24762;
                case "WASM_NO_GC": return isHigh ? 19220 : 19702;
                case "WASM_NO_MEMORIES": return isHigh ? 1900 : 1942;
                case "WASM_NO_PIECES": return isHigh ? 1339 : 2041;
                case "WASM_NO_WASI": return isHigh ? 4162 : 4723;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7131 : 6656;
                case "WASM_NO_SAVED_START": return isHigh ? 2077 : 2671;
                case "WASM_NO_PAUSE": return isHigh ? 6575 : 7102;
                case "WASM_NO_STACKS": return isHigh ? 7121 : 7260;
                case "WASM_NO_JOIN": return isHigh ? 6082 : 4177;
                case "WASM_NO_SERVICES": return isHigh ? 24309 : 24484;
                case "WASM_NO_TRACES": return isHigh ? 3516 : 4797;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20974 : 16959;
                case "WASM_NO_URL": return isHigh ? 3574 : 3255;
                case "WASM_NO_LOADER": return isHigh ? 2894 : 3710;
                case "WASM_ATOMICS": return isHigh ? 2947 : 3518;
                case "WASM_BROWSER": return isHigh ? 125 : 39;
                case "WASM_SIGNATURES": return isHigh ? 9113 : 5356;
                case "WASM_GUESTS": return isHigh ? 36044 : 45739;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8514 : 14143;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 23511 : 26952;
                case "WASM_COMPONENTS": return isHigh ? 92933 : 99076;
                case "WASM_NO_ASYNC": return isHigh ? 19963 : 21193;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
