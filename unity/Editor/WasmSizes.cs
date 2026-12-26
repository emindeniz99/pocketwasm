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
				case "FULL": return isHigh ? 108493 : 115061;
				case "SMALL": return isHigh ? 59438 : 67158;
				case "WASM_NO_VALIDATOR": return isHigh ? 11119 : 9791;
				case "WASM_NO_SIMD": return isHigh ? 9431 : 8883;
				case "WASM_NO_RELAXED_SIMD": return isHigh ? 1102 : 1007;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 6213 : 2236;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 732 : 874;
				case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24336 : 22781;
				case "WASM_NO_GC": return isHigh ? 18446 : 16028;
				case "WASM_NO_WASI": return isHigh ? 5757 : 4175;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 5969 : 2394;
				case "WASM_NO_URL": return isHigh ? 1729 : 1104;
				case "WASM_NO_LOADER": return isHigh ? 0 : 1667;
				case "WASM_SIGNATURES": return isHigh ? 16555 : 8794;
				case "WEB": return isHigh ? 44682 : 37956;
				default: return -1;
			}
		}
	}
}
