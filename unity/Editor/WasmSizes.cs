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
				case "FULL": return isHigh ? 81579 : 85768;
				case "SMALL": return isHigh ? 56587 : 61780;
				case "WASM_NO_VALIDATOR": return isHigh ? 6178 : 7608;
				case "WASM_NO_SIMD": return isHigh ? 6365 : 7578;
				case "WASM_NO_EXCEPTIONS": return isHigh ? 1910 : 5379;
				case "WASM_NO_TAIL_CALLS": return isHigh ? 616 : 947;
				case "WASM_NO_WASI": return isHigh ? 5272 : 6968;
				case "WASM_NO_SNAPSHOTS": return isHigh ? 1249 : 4308;
				case "WASM_NO_URL": return isHigh ? 1437 : 1859;
				case "WASM_LOADER": return isHigh ? 23211 : 18477;
				case "WEB": return isHigh ? 44918 : 37787;
				case "WASM_SIGNATURES": return isHigh ? 1 : 1;
				default: return 0;
			}
		}
	}
}
