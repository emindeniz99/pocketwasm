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
                case "FULL": return isHigh ? 200713 : 204982;
                case "TINY": return isHigh ? 132180 : 143406;
                case "WASM_NO_VALIDATOR": return isHigh ? 9384 : 8105;
                case "WASM_NO_SIMD": return isHigh ? 9247 : 8463;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 32 : 360;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 3867 : 3516;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 3 : 139;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22273 : 22136;
                case "WASM_NO_GC": return isHigh ? 15059 : 13873;
                case "WASM_NO_MEMORIES": return isHigh ? 1993 : 1309;
                case "WASM_NO_PIECES": return isHigh ? 6891 : 6324;
                case "WASM_NO_LOWERED": return isHigh ? 4612 : 4609;
                case "WASM_NO_WASI": return isHigh ? 3532 : 1790;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6385 : 5722;
                case "WASM_NO_SAVED_START": return isHigh ? 2806 : 1368;
                case "WASM_NO_PAUSE": return isHigh ? 8653 : 7622;
                case "WASM_NO_STACKS": return isHigh ? 7740 : 6357;
                case "WASM_NO_JOIN": return isHigh ? 5553 : 4363;
                case "WASM_NO_SERVICES": return isHigh ? 12370 : 11643;
                case "WASM_NO_FILES": return isHigh ? 8456 : 7015;
                case "WASM_NO_TRACES": return isHigh ? 3197 : 2519;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 284 : 183;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 23500 : 17207;
                case "WASM_NO_URL": return isHigh ? 4993 : 4602;
                case "WASM_NO_LOADER": return isHigh ? 4384 : 4511;
                case "WASM_ATOMICS": return isHigh ? 2125 : 2858;
                case "WASM_BROWSER": return isHigh ? 860 : 1399;
                case "WASM_SIGNATURES": return isHigh ? 11089 : 10250;
                case "WASM_GUESTS": return isHigh ? 48357 : 52527;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 19094 : 19492;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26670 : 25769;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 205756 : 201158;
                case "WASM_FAST_LUA": return isHigh ? 179446 : 172375;
                case "WASM_COMPILED": return isHigh ? 4204 : 12975;
                case "WASM_COMPONENTS": return isHigh ? 95253 : 103965;
                case "WASM_NO_ASYNC": return isHigh ? 19057 : 24373;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
