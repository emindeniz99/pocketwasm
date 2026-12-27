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
                case "FULL": return isHigh ? 192859 : 197544;
                case "TINY": return isHigh ? 110567 : 117846;
                case "WASM_NO_VALIDATOR": return isHigh ? 12145 : 11458;
                case "WASM_NO_SIMD": return isHigh ? 11775 : 11801;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 720 : 825;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4350 : 3726;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 363 : 987;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22392 : 23903;
                case "WASM_NO_GC": return isHigh ? 17693 : 19592;
                case "WASM_NO_MEMORIES": return isHigh ? 2489 : 2183;
                case "WASM_NO_PIECES": return isHigh ? 739 : 1062;
                case "WASM_NO_WASI": return isHigh ? 6013 : 3752;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9173 : 6679;
                case "WASM_NO_SAVED_START": return isHigh ? 2376 : 2315;
                case "WASM_NO_PAUSE": return isHigh ? 9597 : 9684;
                case "WASM_NO_STACKS": return isHigh ? 7395 : 7140;
                case "WASM_NO_JOIN": return isHigh ? 7234 : 5976;
                case "WASM_NO_SERVICES": return isHigh ? 14754 : 16005;
                case "WASM_NO_FILES": return isHigh ? 10671 : 9178;
                case "WASM_NO_TRACES": return isHigh ? 4806 : 4273;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 359 : 1419;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25234 : 21230;
                case "WASM_NO_URL": return isHigh ? 6487 : 5905;
                case "WASM_NO_LOADER": return isHigh ? 6123 : 5811;
                case "WASM_LOWERED": return isHigh ? 5112 : 5120;
                case "WASM_ATOMICS": return isHigh ? 2309 : 3253;
                case "WASM_BROWSER": return isHigh ? 920 : 539;
                case "WASM_SIGNATURES": return isHigh ? 9060 : 6668;
                case "WASM_GUESTS": return isHigh ? 45615 : 52708;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 14872 : 19200;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27458 : 29681;
                case "WASM_COMPONENTS": return isHigh ? 93209 : 98804;
                case "WASM_NO_ASYNC": return isHigh ? 20312 : 20830;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
