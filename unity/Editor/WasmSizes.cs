// Written by unity/Size/ticks.sh of the repository. Do not edit.
namespace WasmCore.Editor
{
	static class WasmSizes
	{
		/// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
		public static int Of(string symbol, bool isHigh)
		{
			switch (symbol)
			{
				case "FULL": return isHigh ? 136889 : 151986;
				case "SMALL": return isHigh ? 69179 : 81517;
				case "WASM_NO_VALIDATOR": return isHigh ? 9319 : 11854;
				case "WASM_NO_SIMD": return isHigh ? 6540 : 10312;
				case "WASM_NO_RELAXED_SIMD": return isHigh ? 535 : 586;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 2376 : 4832;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 116 : 1058;
				case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 21585 : 24786;
				case "WASM_NO_GC": return isHigh ? 14309 : 17591;
				case "WASM_NO_MEMORIES": return isHigh ? 2391 : 3507;
				case "WASM_NO_PIECES": return isHigh ? 10 : 2682;
				case "WASM_NO_WASI": return isHigh ? 3315 : 6915;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 4374 : 7822;
				case "WASM_NO_PAUSE": return isHigh ? 4325 : 5460;
				case "WASM_NO_JOIN": return isHigh ? 420 : 6906;
				case "WASM_NO_SERVICES": return isHigh ? 0 : 23623;
				case "WASM_NO_URL": return isHigh ? 3150 : 4101;
				case "WASM_NO_LOADER": return isHigh ? 1155 : 4699;
				case "WASM_SIGNATURES": return isHigh ? 13443 : 7507;
				case "WEB": return isHigh ? 44918 : 37787;
				default: return -1;
			}
		}
	}
}
