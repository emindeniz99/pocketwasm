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
                case "FULL": return isHigh ? 225831 : 242409;
                case "TINY": return isHigh ? 167984 : 180597;
                case "WASM_NO_VALIDATOR": return isHigh ? 10364 : 13617;
                case "WASM_NO_SIMD": return isHigh ? 9408 : 12757;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 889 : 921;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4262 : 5544;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 404 : 683;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23555 : 23540;
                case "WASM_NO_GC": return isHigh ? 16083 : 17912;
                case "WASM_NO_MEMORIES": return isHigh ? 1900 : 3502;
                case "WASM_NO_PIECES": return isHigh ? 4549 : 7185;
                case "WASM_NO_LOWERED": return isHigh ? 3825 : 5386;
                case "WASM_NO_WASI": return isHigh ? 3753 : 5254;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6891 : 10159;
                case "WASM_NO_SAVED_START": return isHigh ? 3081 : 4098;
                case "WASM_NO_PAUSE": return isHigh ? 35956 : 47860;
                case "WASM_NO_STACKS": return isHigh ? 7005 : 10446;
                case "WASM_NO_JOIN": return isHigh ? 4093 : 7253;
                case "WASM_NO_SERVICES": return isHigh ? 42169 : 54056;
                case "WASM_NO_FILES": return isHigh ? 8738 : 12949;
                case "WASM_NO_TRACES": return isHigh ? 3929 : 6998;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1189 : 1030;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 52757 : 43456;
                case "WASM_NO_URL": return isHigh ? 33441 : 45830;
                case "WASM_NO_HTTP": return isHigh ? 28039 : 39710;
                case "WASM_NO_LOADER": return isHigh ? 5052 : 7877;
                case "WASM_ATOMICS": return isHigh ? 2970 : 3504;
                case "WASM_BROWSER": return isHigh ? 4 : 21;
                case "WASM_SIGNATURES": return isHigh ? 10395 : 7129;
                case "WASM_GUESTS": return isHigh ? 48193 : 50024;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 18036 : 16765;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 25820 : 24918;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 208270 : 206911;
                case "WASM_FAST_LUA": return isHigh ? 181433 : 179543;
                case "WASM_COMPILED": return isHigh ? 3330 : 8696;
                case "WASM_COMPONENTS": return isHigh ? 95793 : 101784;
                case "WASM_NO_ASYNC": return isHigh ? 19221 : 23595;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
