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
                case "FULL": return isHigh ? 177325 : 182056;
                case "TINY": return isHigh ? 106420 : 116939;
                case "WASM_NO_VALIDATOR": return isHigh ? 9905 : 8903;
                case "WASM_NO_SIMD": return isHigh ? 9696 : 9452;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 74 : 186;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5737 : 4255;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 81 : 81;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24575 : 23273;
                case "WASM_NO_GC": return isHigh ? 17216 : 15402;
                case "WASM_NO_MEMORIES": return isHigh ? 1618 : 1906;
                case "WASM_NO_PIECES": return isHigh ? 1749 : 1666;
                case "WASM_NO_WASI": return isHigh ? 5384 : 4666;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6832 : 4975;
                case "WASM_NO_SAVED_START": return isHigh ? 2319 : 1868;
                case "WASM_NO_PAUSE": return isHigh ? 8047 : 6129;
                case "WASM_NO_STACKS": return isHigh ? 7328 : 6493;
                case "WASM_NO_JOIN": return isHigh ? 6255 : 3707;
                case "WASM_NO_SERVICES": return isHigh ? 8795 : 7564;
                case "WASM_NO_TRACES": return isHigh ? 3644 : 4649;
                case "WASM_NO_URL": return isHigh ? 4158 : 2783;
                case "WASM_NO_LOADER": return isHigh ? 3306 : 4226;
                case "WASM_ATOMICS": return isHigh ? 3734 : 6145;
                case "WASM_SIGNATURES": return isHigh ? 13201 : 10872;
                case "WASM_COMPONENTS": return isHigh ? 94266 : 99872;
                case "WASM_NO_ASYNC": return isHigh ? 19435 : 23241;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
