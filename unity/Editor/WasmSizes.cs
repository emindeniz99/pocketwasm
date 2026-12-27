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
                case "FULL": return isHigh ? 195424 : 201776;
                case "TINY": return isHigh ? 124007 : 132842;
                case "WASM_NO_VALIDATOR": return isHigh ? 10780 : 9196;
                case "WASM_NO_SIMD": return isHigh ? 10551 : 10784;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1282 : 124;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4695 : 3685;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 619 : 287;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24121 : 24228;
                case "WASM_NO_GC": return isHigh ? 18489 : 18153;
                case "WASM_NO_MEMORIES": return isHigh ? 2517 : 2039;
                case "WASM_NO_PIECES": return isHigh ? 1174 : 1262;
                case "WASM_NO_WASI": return isHigh ? 4612 : 3647;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6534 : 5604;
                case "WASM_NO_SAVED_START": return isHigh ? 2497 : 2007;
                case "WASM_NO_PAUSE": return isHigh ? 5618 : 5705;
                case "WASM_NO_STACKS": return isHigh ? 7117 : 5719;
                case "WASM_NO_JOIN": return isHigh ? 6678 : 4623;
                case "WASM_NO_SERVICES": return isHigh ? 24273 : 24468;
                case "WASM_NO_TRACES": return isHigh ? 3612 : 3347;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21571 : 16798;
                case "WASM_NO_URL": return isHigh ? 3876 : 3459;
                case "WASM_NO_LOADER": return isHigh ? 3699 : 2996;
                case "WASM_ATOMICS": return isHigh ? 3108 : 3865;
                case "WASM_SIGNATURES": return isHigh ? 9600 : 5443;
                case "WASM_COMPONENTS": return isHigh ? 92369 : 98228;
                case "WASM_NO_ASYNC": return isHigh ? 19203 : 21189;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
