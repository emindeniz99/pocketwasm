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
                case "FULL": return isHigh ? 192876 : 197618;
                case "TINY": return isHigh ? 117967 : 126263;
                case "WASM_NO_VALIDATOR": return isHigh ? 13312 : 10607;
                case "WASM_NO_SIMD": return isHigh ? 12919 : 11268;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 889 : 475;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 7206 : 2701;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 454 : 300;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23478 : 23603;
                case "WASM_NO_GC": return isHigh ? 18089 : 18104;
                case "WASM_NO_MEMORIES": return isHigh ? 2780 : 1139;
                case "WASM_NO_PIECES": return isHigh ? 1932 : 173;
                case "WASM_NO_WASI": return isHigh ? 6410 : 4561;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8559 : 6432;
                case "WASM_NO_SAVED_START": return isHigh ? 3678 : 1672;
                case "WASM_NO_PAUSE": return isHigh ? 11370 : 8874;
                case "WASM_NO_STACKS": return isHigh ? 9300 : 6396;
                case "WASM_NO_JOIN": return isHigh ? 7598 : 4528;
                case "WASM_NO_SERVICES": return isHigh ? 13240 : 13594;
                case "WASM_NO_TRACES": return isHigh ? 4938 : 3406;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26767 : 23143;
                case "WASM_NO_URL": return isHigh ? 8148 : 5690;
                case "WASM_NO_LOADER": return isHigh ? 5853 : 4832;
                case "WASM_LOWERED": return isHigh ? 4389 : 3998;
                case "WASM_ATOMICS": return isHigh ? 3241 : 3973;
                case "WASM_BROWSER": return isHigh ? 414 : 732;
                case "WASM_SIGNATURES": return isHigh ? 8289 : 6992;
                case "WASM_GUESTS": return isHigh ? 39459 : 49934;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 9920 : 15036;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26633 : 29271;
                case "WASM_COMPONENTS": return isHigh ? 92800 : 99134;
                case "WASM_NO_ASYNC": return isHigh ? 20788 : 21589;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
