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
                case "FULL": return isHigh ? 193579 : 197932;
                case "TINY": return isHigh ? 111064 : 117719;
                case "WASM_NO_VALIDATOR": return isHigh ? 12335 : 12008;
                case "WASM_NO_SIMD": return isHigh ? 11553 : 11623;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 975 : 1275;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4542 : 3929;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 127 : 737;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22322 : 23945;
                case "WASM_NO_GC": return isHigh ? 17467 : 19786;
                case "WASM_NO_MEMORIES": return isHigh ? 1949 : 2461;
                case "WASM_NO_PIECES": return isHigh ? 997 : 1612;
                case "WASM_NO_WASI": return isHigh ? 5826 : 4287;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8894 : 7546;
                case "WASM_NO_SAVED_START": return isHigh ? 1760 : 2603;
                case "WASM_NO_PAUSE": return isHigh ? 10211 : 10242;
                case "WASM_NO_STACKS": return isHigh ? 8206 : 7520;
                case "WASM_NO_JOIN": return isHigh ? 6689 : 5321;
                case "WASM_NO_SERVICES": return isHigh ? 15102 : 16539;
                case "WASM_NO_FILES": return isHigh ? 10984 : 10015;
                case "WASM_NO_TRACES": return isHigh ? 4111 : 4620;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 545 : 1433;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 24924 : 21255;
                case "WASM_NO_URL": return isHigh ? 7014 : 5832;
                case "WASM_NO_LOADER": return isHigh ? 5767 : 5325;
                case "WASM_LOWERED": return isHigh ? 4935 : 4887;
                case "WASM_ATOMICS": return isHigh ? 2584 : 3141;
                case "WASM_BROWSER": return isHigh ? 835 : 398;
                case "WASM_SIGNATURES": return isHigh ? 9285 : 6056;
                case "WASM_GUESTS": return isHigh ? 47498 : 54040;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 17227 : 20874;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27271 : 28936;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 170000 : 170000;
                case "WASM_FAST_LUA": return isHigh ? 177000 : 177000;
                case "WASM_COMPILED": return isHigh ? 2536 : 2536;
                case "WASM_COMPONENTS": return isHigh ? 92905 : 99866;
                case "WASM_NO_ASYNC": return isHigh ? 20554 : 21756;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
