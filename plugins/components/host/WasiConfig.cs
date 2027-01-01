// wasi:config for components: settings that the game or its server chose. The draft 0.2.0-rc.1, github.com/WebAssembly/wasi-config at f5bf419b, which can still change.
using System.Collections.Generic;
#if !WASM_COMPONENTS
using PocketWasm.Converted;
#endif

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Components
{
    public static class WasiConfig
    {
        const string Name = "wasi:config/store@0.2.0-rc.1";

        /// <summary>Gives a program these settings, to read. The game may change them while it runs.</summary>
        public static ComponentImports AddTo(ComponentImports imports, Dictionary<string, string> settings)
        {
            return imports
                .Add(Name, "get", c =>
                {
                    // A component says itself what it gives.
                    if (!(c[0] is string key))
                        throw new WasmTrap(TrapKind.Trap, "wasi:config gets a text");
                    return Case.Ok(settings.TryGetValue(key, out string value) ? value : null);
                })
                .Add(Name, "get-all", c =>
                {
                    c.Spend(settings.Count * 20L);
                    var r = new object[settings.Count];
                    int i = 0;
                    foreach (KeyValuePair<string, string> one in settings)
                        r[i++] = new object[] { one.Key, one.Value };
                    return Case.Ok(r);
                });
        }
    }
}
