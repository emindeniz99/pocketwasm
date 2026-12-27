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
                case "FULL": return isHigh ? 196397 : 203544;
                case "TINY": return isHigh ? 123989 : 134858;
                case "WASM_NO_VALIDATOR": return isHigh ? 11777 : 9301;
                case "WASM_NO_SIMD": return isHigh ? 10937 : 9819;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 626 : 1297;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4710 : 4509;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 197 : 1125;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24151 : 25327;
                case "WASM_NO_GC": return isHigh ? 18296 : 19279;
                case "WASM_NO_MEMORIES": return isHigh ? 1789 : 2303;
                case "WASM_NO_PIECES": return isHigh ? 1268 : 2189;
                case "WASM_NO_WASI": return isHigh ? 4438 : 5158;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7222 : 6077;
                case "WASM_NO_SAVED_START": return isHigh ? 2402 : 2686;
                case "WASM_NO_PAUSE": return isHigh ? 6182 : 7010;
                case "WASM_NO_STACKS": return isHigh ? 7858 : 6906;
                case "WASM_NO_JOIN": return isHigh ? 6053 : 5466;
                case "WASM_NO_SERVICES": return isHigh ? 24122 : 25622;
                case "WASM_NO_TRACES": return isHigh ? 3349 : 4830;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 21972 : 17046;
                case "WASM_NO_URL": return isHigh ? 3819 : 3936;
                case "WASM_NO_LOADER": return isHigh ? 3732 : 4542;
                case "WASM_LOWERED": return isHigh ? 5641 : 6521;
                case "WASM_ATOMICS": return isHigh ? 2906 : 2434;
                case "WASM_BROWSER": return isHigh ? 234 : 108;
                case "WASM_SIGNATURES": return isHigh ? 8857 : 6428;
                case "WASM_GUESTS": return isHigh ? 36170 : 45367;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 8021 : 14208;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 23599 : 27405;
                case "WASM_COMPONENTS": return isHigh ? 93204 : 100079;
                case "WASM_NO_ASYNC": return isHigh ? 18778 : 22632;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
