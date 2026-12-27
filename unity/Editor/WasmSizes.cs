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
                case "FULL": return isHigh ? 196188 : 203629;
                case "TINY": return isHigh ? 122776 : 131198;
                case "WASM_NO_VALIDATOR": return isHigh ? 10564 : 9842;
                case "WASM_NO_SIMD": return isHigh ? 9828 : 9569;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 55 : 996;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4561 : 3820;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 103 : 112;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23355 : 25629;
                case "WASM_NO_GC": return isHigh ? 17638 : 18376;
                case "WASM_NO_MEMORIES": return isHigh ? 991 : 2423;
                case "WASM_NO_PIECES": return isHigh ? 139 : 1682;
                case "WASM_NO_WASI": return isHigh ? 4799 : 5165;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6702 : 6597;
                case "WASM_NO_SAVED_START": return isHigh ? 2283 : 2617;
                case "WASM_NO_PAUSE": return isHigh ? 8384 : 8530;
                case "WASM_NO_STACKS": return isHigh ? 6489 : 6961;
                case "WASM_NO_JOIN": return isHigh ? 6031 : 5392;
                case "WASM_NO_SERVICES": return isHigh ? 13413 : 14758;
                case "WASM_NO_FILES": return isHigh ? 8105 : 8312;
                case "WASM_NO_TRACES": return isHigh ? 4210 : 4840;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 220 : 957;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26142 : 24434;
                case "WASM_NO_URL": return isHigh ? 5504 : 5714;
                case "WASM_NO_LOADER": return isHigh ? 4732 : 5867;
                case "WASM_LOWERED": return isHigh ? 4093 : 5862;
                case "WASM_ATOMICS": return isHigh ? 2735 : 2692;
                case "WASM_BROWSER": return isHigh ? 196 : 434;
                case "WASM_SIGNATURES": return isHigh ? 9263 : 6145;
                case "WASM_GUESTS": return isHigh ? 47507 : 51158;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 16643 : 18563;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27232 : 27970;
                case "WASM_COMPONENTS": return isHigh ? 94248 : 102083;
                case "WASM_NO_ASYNC": return isHigh ? 19110 : 24112;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
