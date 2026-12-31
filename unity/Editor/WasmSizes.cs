// Written by tools/sizes.py of the repository. Do not edit.
namespace PocketWasm.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 240744 : 248899;
                case "TINY": return isHigh ? 173890 : 179086;
                case "WASM_NO_VALIDATOR": return isHigh ? 12341 : 12194;
                case "WASM_NO_SIMD": return isHigh ? 12417 : 14177;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 887 : 821;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6946 : 5389;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 856 : 798;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22462 : 23808;
                case "WASM_NO_GC": return isHigh ? 17294 : 18295;
                case "WASM_NO_MEMORIES": return isHigh ? 3076 : 3399;
                case "WASM_NO_PIECES": return isHigh ? 10025 : 10165;
                case "WASM_NO_LOWERED": return isHigh ? 9233 : 8599;
                case "WASM_NO_WASI": return isHigh ? 6944 : 4676;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15509 : 17167;
                case "WASM_NO_SAVED_START": return isHigh ? 8392 : 7513;
                case "WASM_NO_PAUSE": return isHigh ? 37859 : 40650;
                case "WASM_NO_STACKS": return isHigh ? 10391 : 11381;
                case "WASM_NO_JOIN": return isHigh ? 6759 : 5861;
                case "WASM_NO_SERVICES": return isHigh ? 39445 : 43632;
                case "WASM_NO_FILES": return isHigh ? 11642 : 11532;
                case "WASM_NO_TRACES": return isHigh ? 4983 : 4969;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1478 : 1494;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 53760 : 42306;
                case "WASM_NO_URL": return isHigh ? 32863 : 33326;
                case "WASM_NO_HTTP": return isHigh ? 24315 : 25829;
                case "WASM_NO_LOADER": return isHigh ? 8737 : 9316;
                case "WASM_ATOMICS": return isHigh ? 3133 : 1817;
                case "WASM_BROWSER": return isHigh ? 447 : 47;
                case "WASM_SIGNATURES": return isHigh ? 9693 : 6572;
                case "WASM_GUESTS": return isHigh ? 49749 : 56997;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 14966 : 22514;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 30211 : 32866;
                case "WASM_COMPILED": return isHigh ? 2455 : 9038;
                case "WASM_COMPONENTS": return isHigh ? 96167 : 100657;
                case "WASM_NO_ASYNC": return isHigh ? 22138 : 22193;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
