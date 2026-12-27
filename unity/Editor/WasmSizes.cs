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
                case "FULL": return isHigh ? 189303 : 196216;
                case "TINY": return isHigh ? 114854 : 124337;
                case "WASM_NO_VALIDATOR": return isHigh ? 12182 : 13166;
                case "WASM_NO_SIMD": return isHigh ? 12572 : 12415;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 777 : 1086;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6331 : 5201;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 633 : 529;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24074 : 25295;
                case "WASM_NO_GC": return isHigh ? 18275 : 19296;
                case "WASM_NO_MEMORIES": return isHigh ? 3279 : 1891;
                case "WASM_NO_PIECES": return isHigh ? 1372 : 1415;
                case "WASM_NO_WASI": return isHigh ? 6668 : 5964;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9718 : 8199;
                case "WASM_NO_SAVED_START": return isHigh ? 3143 : 3080;
                case "WASM_NO_PAUSE": return isHigh ? 10198 : 12025;
                case "WASM_NO_STACKS": return isHigh ? 9734 : 8679;
                case "WASM_NO_JOIN": return isHigh ? 9104 : 7521;
                case "WASM_NO_SERVICES": return isHigh ? 11973 : 14930;
                case "WASM_NO_TRACES": return isHigh ? 5441 : 5183;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26647 : 23514;
                case "WASM_NO_URL": return isHigh ? 7508 : 7455;
                case "WASM_NO_LOADER": return isHigh ? 7219 : 6252;
                case "WASM_LOWERED": return isHigh ? 3530 : 4205;
                case "WASM_ATOMICS": return isHigh ? 3408 : 3594;
                case "WASM_BROWSER": return isHigh ? 177 : 266;
                case "WASM_SIGNATURES": return isHigh ? 9419 : 6467;
                case "WASM_GUESTS": return isHigh ? 38791 : 46993;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8650 : 13082;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26108 : 28538;
                case "WASM_COMPONENTS": return isHigh ? 93404 : 97453;
                case "WASM_NO_ASYNC": return isHigh ? 21611 : 22772;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
