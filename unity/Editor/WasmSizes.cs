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
				case "CORE": return isHigh ? 62310 : 63337;
				case "FULL": return isHigh ? 126760 : 145339;
				case "SMALL": return isHigh ? 62020 : 60260;
				default: return 0;
			}
		}
	}
}
