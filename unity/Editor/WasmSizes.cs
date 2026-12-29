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
                case "FULL": return isHigh ? 240506 : 247912;
                case "TINY": return isHigh ? 174122 : 178686;
                case "WASM_NO_VALIDATOR": return isHigh ? 12473 : 13986;
                case "WASM_NO_SIMD": return isHigh ? 12535 : 14810;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 982 : 962;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6862 : 6053;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 739 : 903;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 22389 : 23925;
                case "WASM_NO_GC": return isHigh ? 16702 : 18092;
                case "WASM_NO_MEMORIES": return isHigh ? 3963 : 3996;
                case "WASM_NO_PIECES": return isHigh ? 10455 : 10187;
                case "WASM_NO_LOWERED": return isHigh ? 9665 : 9401;
                case "WASM_NO_WASI": return isHigh ? 7017 : 6067;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 15569 : 16554;
                case "WASM_NO_SAVED_START": return isHigh ? 8603 : 7668;
                case "WASM_NO_PAUSE": return isHigh ? 38335 : 41510;
                case "WASM_NO_STACKS": return isHigh ? 10569 : 10473;
                case "WASM_NO_JOIN": return isHigh ? 7731 : 6165;
                case "WASM_NO_SERVICES": return isHigh ? 39500 : 42165;
                case "WASM_NO_FILES": return isHigh ? 11469 : 11999;
                case "WASM_NO_TRACES": return isHigh ? 5774 : 5666;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 1244 : 1523;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 53173 : 41825;
                case "WASM_NO_URL": return isHigh ? 33122 : 32772;
                case "WASM_NO_HTTP": return isHigh ? 24373 : 25076;
                case "WASM_NO_LOADER": return isHigh ? 8505 : 8402;
                case "WASM_ATOMICS": return isHigh ? 2084 : 2740;
                case "WASM_BROWSER": return isHigh ? 86 : 763;
                case "WASM_SIGNATURES": return isHigh ? 9512 : 6397;
                case "WASM_GUESTS": return isHigh ? 49010 : 56693;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 14740 : 21174;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 29678 : 32315;
                case "WASM_COMPILED": return isHigh ? 2760 : 9024;
                case "WASM_COMPONENTS": return isHigh ? 95754 : 100708;
                case "WASM_NO_ASYNC": return isHigh ? 21789 : 21596;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
