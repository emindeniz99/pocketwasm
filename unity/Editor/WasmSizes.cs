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
				case "FULL": return isHigh ? 88691 : 91883;
				case "SMALL": return isHigh ? 60478 : 65486;
				case "WASM_NO_VALIDATOR": return isHigh ? 8664 : 7258;
				case "WASM_NO_SIMD": return isHigh ? 9213 : 7832;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 5998 : 4353;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 1311 : 816;
				case "WASM_NO_WASI": return isHigh ? 8560 : 5269;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 9453 : 8339;
				case "WASM_NO_URL": return isHigh ? 1751 : 1680;
				case "WASM_LOADER": return isHigh ? 862 : 3240;
				case "WASM_SIGNATURES": return isHigh ? 11814 : 8959;
				case "WEB": return isHigh ? 44918 : 37787;
				default: return 0;
			}
		}
	}
}
