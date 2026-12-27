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
                case "FULL": return isHigh ? 194419 : 200988;
                case "TINY": return isHigh ? 111871 : 120686;
                case "WASM_NO_VALIDATOR": return isHigh ? 11594 : 10482;
                case "WASM_NO_SIMD": return isHigh ? 12002 : 10581;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 137 : 758;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5005 : 4171;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 99 : 199;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23451 : 25155;
                case "WASM_NO_GC": return isHigh ? 18307 : 20169;
                case "WASM_NO_MEMORIES": return isHigh ? 1796 : 3060;
                case "WASM_NO_PIECES": return isHigh ? 491 : 1073;
                case "WASM_NO_WASI": return isHigh ? 5034 : 5097;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8139 : 6544;
                case "WASM_NO_SAVED_START": return isHigh ? 2252 : 2947;
                case "WASM_NO_PAUSE": return isHigh ? 8946 : 9881;
                case "WASM_NO_STACKS": return isHigh ? 7929 : 6955;
                case "WASM_NO_JOIN": return isHigh ? 6803 : 5236;
                case "WASM_NO_SERVICES": return isHigh ? 14525 : 16438;
                case "WASM_NO_FILES": return isHigh ? 9322 : 9587;
                case "WASM_NO_TRACES": return isHigh ? 4001 : 4850;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 258 : 786;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26774 : 24706;
                case "WASM_NO_URL": return isHigh ? 6535 : 6503;
                case "WASM_NO_LOADER": return isHigh ? 5205 : 5560;
                case "WASM_LOWERED": return isHigh ? 4514 : 4141;
                case "WASM_ATOMICS": return isHigh ? 2969 : 3527;
                case "WASM_BROWSER": return isHigh ? 888 : 554;
                case "WASM_SIGNATURES": return isHigh ? 9160 : 5614;
                case "WASM_GUESTS": return isHigh ? 46282 : 51690;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 16098 : 19142;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27273 : 28741;
                case "WASM_COMPONENTS": return isHigh ? 93477 : 99574;
                case "WASM_NO_ASYNC": return isHigh ? 19797 : 22233;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
