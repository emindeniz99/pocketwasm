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
                case "FULL": return isHigh ? 233236 : 240634;
                case "TINY": return isHigh ? 170273 : 175691;
                case "WASM_NO_VALIDATOR": return isHigh ? 10176 : 11491;
                case "WASM_NO_SIMD": return isHigh ? 10083 : 12915;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 866 : 1061;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5333 : 7990;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 830 : 1482;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 20773 : 23430;
                case "WASM_NO_GC": return isHigh ? 14609 : 17038;
                case "WASM_NO_MEMORIES": return isHigh ? 2721 : 4487;
                case "WASM_NO_PIECES": return isHigh ? 8131 : 10226;
                case "WASM_NO_LOWERED": return isHigh ? 7040 : 9735;
                case "WASM_NO_WASI": return isHigh ? 4903 : 6560;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 11657 : 13442;
                case "WASM_NO_SAVED_START": return isHigh ? 5017 : 7113;
                case "WASM_NO_PAUSE": return isHigh ? 35615 : 38185;
                case "WASM_NO_STACKS": return isHigh ? 9063 : 10387;
                case "WASM_NO_JOIN": return isHigh ? 5181 : 8099;
                case "WASM_NO_SERVICES": return isHigh ? 36620 : 40014;
                case "WASM_NO_FILES": return isHigh ? 9556 : 11033;
                case "WASM_NO_TRACES": return isHigh ? 5048 : 7281;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 729 : 2627;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 46831 : 34477;
                case "WASM_NO_URL": return isHigh ? 30752 : 33628;
                case "WASM_NO_HTTP": return isHigh ? 23669 : 24448;
                case "WASM_NO_LOADER": return isHigh ? 5693 : 9280;
                case "WASM_ATOMICS": return isHigh ? 3087 : 2559;
                case "WASM_BROWSER": return isHigh ? 926 : 463;
                case "WASM_SIGNATURES": return isHigh ? 11953 : 7814;
                case "WASM_GUESTS": return isHigh ? 48915 : 51261;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 16270 : 18162;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 26947 : 27522;
                case "WASM_FAST_JAVASCRIPT": return isHigh ? 209641 : 205312;
                case "WASM_FAST_LUA": return isHigh ? 182470 : 180503;
                case "WASM_COMPILED": return isHigh ? 2738 : 11167;
                case "WASM_COMPONENTS": return isHigh ? 97456 : 103454;
                case "WASM_NO_ASYNC": return isHigh ? 21353 : 25160;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
