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
                case "FULL": return isHigh ? 193457 : 197738;
                case "TINY": return isHigh ? 111523 : 118169;
                case "WASM_NO_VALIDATOR": return isHigh ? 12364 : 11868;
                case "WASM_NO_SIMD": return isHigh ? 11699 : 11797;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1152 : 1024;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5330 : 3546;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 362 : 171;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22825 : 24390;
                case "WASM_NO_GC": return isHigh ? 17653 : 19086;
                case "WASM_NO_MEMORIES": return isHigh ? 2303 : 2170;
                case "WASM_NO_PIECES": return isHigh ? 1119 : 1067;
                case "WASM_NO_WASI": return isHigh ? 5507 : 4281;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9071 : 7327;
                case "WASM_NO_SAVED_START": return isHigh ? 2374 : 2326;
                case "WASM_NO_PAUSE": return isHigh ? 10217 : 9806;
                case "WASM_NO_STACKS": return isHigh ? 8099 : 6980;
                case "WASM_NO_JOIN": return isHigh ? 6903 : 5011;
                case "WASM_NO_SERVICES": return isHigh ? 15404 : 16339;
                case "WASM_NO_FILES": return isHigh ? 11259 : 9286;
                case "WASM_NO_TRACES": return isHigh ? 4157 : 3734;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 502 : 1118;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25061 : 20524;
                case "WASM_NO_URL": return isHigh ? 7127 : 5364;
                case "WASM_NO_LOADER": return isHigh ? 5650 : 5338;
                case "WASM_LOWERED": return isHigh ? 5942 : 7100;
                case "WASM_ATOMICS": return isHigh ? 2479 : 3370;
                case "WASM_BROWSER": return isHigh ? 611 : 628;
                case "WASM_SIGNATURES": return isHigh ? 9051 : 6484;
                case "WASM_GUESTS": return isHigh ? 45171 : 51038;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 16934 : 19328;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 25368 : 26302;
                case "WASM_COMPONENTS": return isHigh ? 92859 : 100193;
                case "WASM_NO_ASYNC": return isHigh ? 20169 : 21521;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
