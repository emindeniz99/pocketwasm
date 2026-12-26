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
				case "FULL": return isHigh ? 123781 : 159900;
				case "SMALL": return isHigh ? 62834 : 73259;
				case "WASM_NO_VALIDATOR": return isHigh ? 12318 : 12997;
				case "WASM_NO_SIMD": return isHigh ? 13654 : 12792;
				case "WASM_NO_RELAXED_SIMD": return isHigh ? 1112 : 1609;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 5981 : 4682;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 1487 : 1085;
				case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 25139 : 26487;
				case "WASM_NO_GC": return isHigh ? 19329 : 18606;
				case "WASM_NO_MEMORIES": return isHigh ? 4084 : 4038;
				case "WASM_NO_PIECES": return isHigh ? 3756 : 3591;
				case "WASM_NO_WASI": return isHigh ? 6305 : 4358;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 6312 : 4706;
				case "WASM_NO_PAUSE": return isHigh ? 5000 : 4911;
				case "WASM_NO_JOIN": return isHigh ? 2118 : 5403;
				case "WASM_NO_SERVICES": return isHigh ? 0 : 23623;
				case "WASM_NO_URL": return isHigh ? 1377 : 1758;
				case "WASM_NO_LOADER": return isHigh ? 0 : 2941;
				case "WASM_SIGNATURES": return isHigh ? 19423 : 10980;
				case "WEB": return isHigh ? 44682 : 37956;
				default: return -1;
			}
		}
	}
}
