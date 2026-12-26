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
                case "FULL": return isHigh ? 193958 : 199055;
                case "TINY": return isHigh ? 122204 : 130218;
                case "WASM_NO_VALIDATOR": return isHigh ? 11413 : 9315;
                case "WASM_NO_SIMD": return isHigh ? 11655 : 9936;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 645 : 576;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5230 : 2713;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 365 : 1019;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24100 : 23333;
                case "WASM_NO_GC": return isHigh ? 19185 : 18010;
                case "WASM_NO_MEMORIES": return isHigh ? 1823 : 1121;
                case "WASM_NO_PIECES": return isHigh ? 2038 : 1142;
                case "WASM_NO_WASI": return isHigh ? 5016 : 3181;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7176 : 5424;
                case "WASM_NO_SAVED_START": return isHigh ? 2070 : 1226;
                case "WASM_NO_PAUSE": return isHigh ? 5443 : 5142;
                case "WASM_NO_STACKS": return isHigh ? 7568 : 5853;
                case "WASM_NO_JOIN": return isHigh ? 6221 : 3618;
                case "WASM_NO_SERVICES": return isHigh ? 24754 : 23661;
                case "WASM_NO_TRACES": return isHigh ? 3521 : 3001;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 22177 : 18375;
                case "WASM_NO_URL": return isHigh ? 3715 : 2773;
                case "WASM_NO_LOADER": return isHigh ? 4175 : 2496;
                case "WASM_ATOMICS": return isHigh ? 2878 : 4297;
                case "WASM_SIGNATURES": return isHigh ? 9159 : 6526;
                case "WASM_COMPONENTS": return isHigh ? 91417 : 98525;
                case "WASM_NO_ASYNC": return isHigh ? 20074 : 20734;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
