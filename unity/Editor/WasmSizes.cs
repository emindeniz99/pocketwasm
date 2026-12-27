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
                case "FULL": return isHigh ? 194318 : 200530;
                case "TINY": return isHigh ? 119566 : 127596;
                case "WASM_NO_VALIDATOR": return isHigh ? 12099 : 10094;
                case "WASM_NO_SIMD": return isHigh ? 12291 : 10514;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 347 : 650;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4793 : 3641;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 211 : 270;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23328 : 24421;
                case "WASM_NO_GC": return isHigh ? 18031 : 19847;
                case "WASM_NO_MEMORIES": return isHigh ? 1952 : 2298;
                case "WASM_NO_PIECES": return isHigh ? 1026 : 636;
                case "WASM_NO_WASI": return isHigh ? 5224 : 4712;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8408 : 6076;
                case "WASM_NO_SAVED_START": return isHigh ? 2452 : 2433;
                case "WASM_NO_PAUSE": return isHigh ? 9171 : 9588;
                case "WASM_NO_STACKS": return isHigh ? 8324 : 6755;
                case "WASM_NO_JOIN": return isHigh ? 7023 : 4842;
                case "WASM_NO_SERVICES": return isHigh ? 15042 : 16422;
                case "WASM_NO_FILES": return isHigh ? 9601 : 8802;
                case "WASM_NO_TRACES": return isHigh ? 4050 : 4103;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26947 : 24693;
                case "WASM_NO_URL": return isHigh ? 6627 : 6223;
                case "WASM_NO_LOADER": return isHigh ? 5887 : 4985;
                case "WASM_LOWERED": return isHigh ? 3946 : 5843;
                case "WASM_ATOMICS": return isHigh ? 2647 : 3936;
                case "WASM_BROWSER": return isHigh ? 887 : 449;
                case "WASM_SIGNATURES": return isHigh ? 9330 : 6585;
                case "WASM_GUESTS": return isHigh ? 39915 : 50325;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 9567 : 15714;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27440 : 29561;
                case "WASM_COMPONENTS": return isHigh ? 93594 : 99572;
                case "WASM_NO_ASYNC": return isHigh ? 20219 : 21348;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
