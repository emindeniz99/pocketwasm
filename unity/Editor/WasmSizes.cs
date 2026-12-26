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
                case "FULL": return isHigh ? 194589 : 199645;
                case "TINY": return isHigh ? 122601 : 130386;
                case "WASM_NO_VALIDATOR": return isHigh ? 12189 : 10179;
                case "WASM_NO_SIMD": return isHigh ? 11751 : 11163;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 787 : 737;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5273 : 3990;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 533 : 322;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24188 : 24276;
                case "WASM_NO_GC": return isHigh ? 19198 : 19521;
                case "WASM_NO_MEMORIES": return isHigh ? 2254 : 1945;
                case "WASM_NO_PIECES": return isHigh ? 2396 : 1657;
                case "WASM_NO_WASI": return isHigh ? 4814 : 3956;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7615 : 5779;
                case "WASM_NO_SAVED_START": return isHigh ? 2385 : 2316;
                case "WASM_NO_PAUSE": return isHigh ? 10838 : 5939;
                case "WASM_NO_STACKS": return isHigh ? 8372 : 6662;
                case "WASM_NO_JOIN": return isHigh ? 6289 : 4363;
                case "WASM_NO_SERVICES": return isHigh ? 24674 : 24856;
                case "WASM_NO_TRACES": return isHigh ? 3962 : 3638;
                case "WASM_NO_URL": return isHigh ? 3921 : 3188;
                case "WASM_NO_LOADER": return isHigh ? 4338 : 3436;
                case "WASM_ATOMICS": return isHigh ? 2559 : 3298;
                case "WASM_SIGNATURES": return isHigh ? 8844 : 5629;
                case "WASM_COMPONENTS": return isHigh ? 91355 : 96702;
                case "WASM_NO_ASYNC": return isHigh ? 20434 : 20315;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
