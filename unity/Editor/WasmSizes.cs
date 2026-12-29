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
                case "FULL": return isHigh ? 240744 : 255620;
                case "TINY": return isHigh ? 173890 : 189703;
                case "WASM_NO_VALIDATOR": return isHigh ? 12341 : 9115;
                case "WASM_NO_SIMD": return isHigh ? 12417 : 10429;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 887 : 437;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6946 : 3822;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 856 : 199;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22462 : 23991;
                case "WASM_NO_GC": return isHigh ? 17294 : 17100;
                case "WASM_NO_MEMORIES": return isHigh ? 3076 : 2106;
                case "WASM_NO_PIECES": return isHigh ? 10025 : 8119;
                case "WASM_NO_LOWERED": return isHigh ? 9233 : 6684;
                case "WASM_NO_WASI": return isHigh ? 6944 : 3543;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15509 : 14291;
                case "WASM_NO_SAVED_START": return isHigh ? 8392 : 5513;
                case "WASM_NO_PAUSE": return isHigh ? 37859 : 37420;
                case "WASM_NO_STACKS": return isHigh ? 10391 : 7959;
                case "WASM_NO_JOIN": return isHigh ? 6759 : 4046;
                case "WASM_NO_SERVICES": return isHigh ? 39445 : 39062;
                case "WASM_NO_FILES": return isHigh ? 11642 : 8294;
                case "WASM_NO_TRACES": return isHigh ? 4983 : 4093;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1478 : 809;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 53760 : 49027;
                case "WASM_NO_URL": return isHigh ? 32863 : 40047;
                case "WASM_NO_HTTP": return isHigh ? 24315 : 25883;
                case "WASM_NO_LOADER": return isHigh ? 8737 : 16037;
                case "WASM_ATOMICS": return isHigh ? 3133 : 1846;
                case "WASM_BROWSER": return isHigh ? 447 : 1123;
                case "WASM_SIGNATURES": return isHigh ? 9693 : 6601;
                case "WASM_GUESTS": return isHigh ? 49749 : 57248;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 14966 : 20565;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 30211 : 31168;
                case "WASM_COMPILED": return isHigh ? 2455 : 9977;
                case "WASM_COMPONENTS": return isHigh ? 96167 : 104397;
                case "WASM_NO_ASYNC": return isHigh ? 22138 : 23026;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
