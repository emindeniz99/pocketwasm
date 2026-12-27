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
                case "FULL": return isHigh ? 191833 : 197791;
                case "TINY": return isHigh ? 117357 : 126693;
                case "WASM_NO_VALIDATOR": return isHigh ? 12329 : 10678;
                case "WASM_NO_SIMD": return isHigh ? 11862 : 11499;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1228 : 453;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5829 : 3421;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 368 : 144;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24581 : 23294;
                case "WASM_NO_GC": return isHigh ? 18620 : 19444;
                case "WASM_NO_MEMORIES": return isHigh ? 2511 : 1309;
                case "WASM_NO_PIECES": return isHigh ? 1039 : 1101;
                case "WASM_NO_WASI": return isHigh ? 6835 : 4909;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8566 : 6813;
                case "WASM_NO_SAVED_START": return isHigh ? 2429 : 2558;
                case "WASM_NO_PAUSE": return isHigh ? 11239 : 10424;
                case "WASM_NO_STACKS": return isHigh ? 8250 : 7299;
                case "WASM_NO_JOIN": return isHigh ? 7797 : 5194;
                case "WASM_NO_SERVICES": return isHigh ? 12294 : 13426;
                case "WASM_NO_TRACES": return isHigh ? 4911 : 3651;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 27340 : 22923;
                case "WASM_NO_URL": return isHigh ? 6972 : 5736;
                case "WASM_NO_LOADER": return isHigh ? 6164 : 5224;
                case "WASM_LOWERED": return isHigh ? 3424 : 2752;
                case "WASM_ATOMICS": return isHigh ? 3898 : 3805;
                case "WASM_BROWSER": return isHigh ? 764 : 834;
                case "WASM_SIGNATURES": return isHigh ? 9095 : 6764;
                case "WASM_GUESTS": return isHigh ? 39137 : 49030;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8749 : 14103;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26271 : 29368;
                case "WASM_COMPONENTS": return isHigh ? 93296 : 99875;
                case "WASM_NO_ASYNC": return isHigh ? 21044 : 21726;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
