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
                case "FULL": return isHigh ? 194598 : 201526;
                case "TINY": return isHigh ? 121999 : 130411;
                case "WASM_NO_VALIDATOR": return isHigh ? 11167 : 10982;
                case "WASM_NO_SIMD": return isHigh ? 10684 : 9967;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 37 : 1486;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4991 : 3963;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 195 : 908;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23829 : 24854;
                case "WASM_NO_GC": return isHigh ? 18986 : 20374;
                case "WASM_NO_MEMORIES": return isHigh ? 1507 : 2470;
                case "WASM_NO_PIECES": return isHigh ? 1169 : 2231;
                case "WASM_NO_WASI": return isHigh ? 3993 : 4697;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6939 : 6406;
                case "WASM_NO_SAVED_START": return isHigh ? 1703 : 2652;
                case "WASM_NO_PAUSE": return isHigh ? 6224 : 6889;
                case "WASM_NO_STACKS": return isHigh ? 6955 : 6986;
                case "WASM_NO_JOIN": return isHigh ? 5800 : 4747;
                case "WASM_NO_SERVICES": return isHigh ? 24164 : 24760;
                case "WASM_NO_TRACES": return isHigh ? 3206 : 4814;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20594 : 17198;
                case "WASM_NO_URL": return isHigh ? 3194 : 3460;
                case "WASM_NO_LOADER": return isHigh ? 2443 : 4330;
                case "WASM_ATOMICS": return isHigh ? 3249 : 3305;
                case "WASM_SIGNATURES": return isHigh ? 9550 : 5229;
                case "WASM_GUESTS": return isHigh ? 35564 : 39017;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 7890 : 8200;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 24228 : 25793;
                case "WASM_COMPONENTS": return isHigh ? 92884 : 98992;
                case "WASM_NO_ASYNC": return isHigh ? 19995 : 22030;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
