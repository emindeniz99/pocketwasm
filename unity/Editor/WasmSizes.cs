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
                case "FULL": return isHigh ? 193459 : 197986;
                case "TINY": return isHigh ? 110735 : 117964;
                case "WASM_NO_VALIDATOR": return isHigh ? 12343 : 11794;
                case "WASM_NO_SIMD": return isHigh ? 11828 : 11110;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 738 : 467;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5400 : 3647;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 126 : 29;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22381 : 23779;
                case "WASM_NO_GC": return isHigh ? 17534 : 19228;
                case "WASM_NO_MEMORIES": return isHigh ? 1838 : 2498;
                case "WASM_NO_PIECES": return isHigh ? 636 : 1058;
                case "WASM_NO_WASI": return isHigh ? 5878 : 3585;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8918 : 7050;
                case "WASM_NO_SAVED_START": return isHigh ? 2234 : 2320;
                case "WASM_NO_PAUSE": return isHigh ? 9806 : 10678;
                case "WASM_NO_STACKS": return isHigh ? 7824 : 6997;
                case "WASM_NO_JOIN": return isHigh ? 6747 : 4676;
                case "WASM_NO_SERVICES": return isHigh ? 15050 : 15980;
                case "WASM_NO_FILES": return isHigh ? 10885 : 9506;
                case "WASM_NO_TRACES": return isHigh ? 4019 : 4105;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 537 : 842;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 25027 : 20663;
                case "WASM_NO_URL": return isHigh ? 7139 : 5619;
                case "WASM_NO_LOADER": return isHigh ? 5511 : 5252;
                case "WASM_LOWERED": return isHigh ? 5092 : 4897;
                case "WASM_ATOMICS": return isHigh ? 2520 : 3734;
                case "WASM_BROWSER": return isHigh ? 977 : 498;
                case "WASM_SIGNATURES": return isHigh ? 9003 : 6435;
                case "WASM_GUESTS": return isHigh ? 47623 : 54190;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 17493 : 21186;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 27191 : 28563;
                case "WASM_COMPONENTS": return isHigh ? 93130 : 100278;
                case "WASM_NO_ASYNC": return isHigh ? 20133 : 21673;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
