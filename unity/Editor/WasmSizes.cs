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
                case "FULL": return isHigh ? 193313 : 198061;
                case "TINY": return isHigh ? 110567 : 117846;
                case "WASM_NO_VALIDATOR": return isHigh ? 12062 : 11828;
                case "WASM_NO_SIMD": return isHigh ? 11499 : 11922;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1066 : 810;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4591 : 3570;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 288 : 539;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22480 : 23928;
                case "WASM_NO_GC": return isHigh ? 17518 : 19457;
                case "WASM_NO_MEMORIES": return isHigh ? 2037 : 2427;
                case "WASM_NO_PIECES": return isHigh ? 1077 : 1444;
                case "WASM_NO_WASI": return isHigh ? 5946 : 3959;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8985 : 7467;
                case "WASM_NO_SAVED_START": return isHigh ? 2075 : 2826;
                case "WASM_NO_PAUSE": return isHigh ? 10464 : 9686;
                case "WASM_NO_STACKS": return isHigh ? 7647 : 7757;
                case "WASM_NO_JOIN": return isHigh ? 6765 : 5012;
                case "WASM_NO_SERVICES": return isHigh ? 15192 : 16488;
                case "WASM_NO_FILES": return isHigh ? 10953 : 9821;
                case "WASM_NO_TRACES": return isHigh ? 4314 : 4704;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 668 : 1561;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25132 : 20843;
                case "WASM_NO_URL": return isHigh ? 7030 : 6029;
                case "WASM_NO_LOADER": return isHigh ? 5935 : 5571;
                case "WASM_LOWERED": return isHigh ? 5112 : 5120;
                case "WASM_ATOMICS": return isHigh ? 2555 : 3399;
                case "WASM_BROWSER": return isHigh ? 979 : 763;
                case "WASM_SIGNATURES": return isHigh ? 8939 : 6118;
                case "WASM_GUESTS": return isHigh ? 47505 : 53990;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 17158 : 20802;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27553 : 28854;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 173729 : 172908;
                case "WASM_FAST_LUA": return isHigh ? 182266 : 176847;
                case "WASM_COMPILED": return isHigh ? 2731 : 7538;
                case "WASM_COMPONENTS": return isHigh ? 93003 : 99929;
                case "WASM_NO_ASYNC": return isHigh ? 20539 : 21488;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
