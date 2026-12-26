// Written by unity/Size/ticks.sh of the repository. Do not edit.
namespace WasmCore.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 147605 : 189697;
                case "TINY": return isHigh ? 75075 : 121610;
                case "WASM_NO_VALIDATOR": return isHigh ? 8495 : 10123;
                case "WASM_NO_SIMD": return isHigh ? 9932 : 10396;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 75 : 1251;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5635 : 3377;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 2 : 1109;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23962 : 22373;
                case "WASM_NO_GC": return isHigh ? 16469 : 16123;
                case "WASM_NO_MEMORIES": return isHigh ? 1466 : 1879;
                case "WASM_NO_PIECES": return isHigh ? 2864 : 1240;
                case "WASM_NO_WASI": return isHigh ? 6401 : 4217;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8043 : 7492;
                case "WASM_NO_PAUSE": return isHigh ? 7279 : 11325;
                case "WASM_NO_JOIN": return isHigh ? 1759 : 3669;
                case "WASM_NO_SERVICES": return isHigh ? 0 : 22631;
                case "WASM_NO_URL": return isHigh ? 5917 : 2034;
                case "WASM_NO_LOADER": return isHigh ? 5048 : 3748;
                case "WASM_SIGNATURES": return isHigh ? 13353 : 8478;
                case "WEB": return isHigh ? 44918 : 37787;
                case "WASM_NO_TRACES": return isHigh ? 6037 : 7194;
                case "WASM_GUESTS": return isHigh ? 0 : 29736;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 0 : 4756;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 0 : 21865;
                case "WASM_COMPONENTS": return isHigh ? 5798 : 95851;
                case "WASM_NO_ASYNC": return isHigh ? 331 : 21333;
                case "WASM_ATOMICS": return isHigh ? 3291 : 4420;
                case "WASM_NO_SAVED_START": return isHigh ? 2548 : 2145;
                case "WASM_NO_STACKS": return isHigh ? 0 : 3141;
                default: return -1;
            }
        }
    }
}
