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
				case "FULL": return isHigh ? 127133 : 133180;
				case "SMALL": return isHigh ? 61816 : 71999;
				case "WASM_NO_VALIDATOR": return isHigh ? 11919 : 10482;
				case "WASM_NO_SIMD": return isHigh ? 9805 : 11158;
				case "WASM_NO_RELAXED_SIMD": return isHigh ? 1264 : 2188;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 6594 : 3652;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 1811 : 1113;
				case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24102 : 23706;
				case "WASM_NO_GC": return isHigh ? 18153 : 17448;
				case "WASM_NO_WASI": return isHigh ? 7835 : 7242;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 7535 : 6973;
				case "WASM_NO_PAUSE": return isHigh ? 4797 : 5107;
				case "WASM_NO_URL": return isHigh ? 6325 : 3881;
				case "WASM_NO_LOADER": return isHigh ? 3103 : 3297;
				case "WASM_SIGNATURES": return isHigh ? 8071 : 7748;
				case "WEB": return isHigh ? 44918 : 37787;
				default: return -1;
			}
		}
	}
}
