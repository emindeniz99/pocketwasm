using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>Add it to an empty object and press Play: a plugin in C (orbit.c.txt) moves a cube.</summary>
    public sealed class OrbitSample : MonoBehaviour
    {
        WasmBehaviour plugin;
        Transform cube;

        void Start()
        {
            // Not GameObject.CreatePrimitive: it wants a collider and a shader, and Unity leaves both out of a build whose scenes do not use them. The shader is in Resources, so it is in the build.
            var o = new GameObject("Cube");
            o.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            o.AddComponent<MeshRenderer>().material = new Material(Resources.Load<Shader>("orbit-cube"));
            cube = o.transform;
            // The same in the Inspector: a component WebAssembly with the file, StartFunction and FrameFunction.
            plugin = WasmBehaviour.Create(gameObject, Resources.Load<WasmFile>("orbit"));
            plugin.StartFunction = "start";
            plugin.FrameFunction = "update";
            // The plugin can call these two functions and nothing else of the game. "fff:" is three floats and no result, "ii:" the place and length of a text.
            plugin.Imports.Add("game", "move", "fff:", c =>
            {
                cube.position = new Vector3(c.Float(0), c.Float(1), c.Float(2));
                return 0;
            });
            plugin.Imports.Add("game", "say", "ii:", c =>
            {
                Debug.Log(c.Text(0));
                return 0;
            });
        }

        /// <summary>Calls a function of the plugin.</summary>
        public float Faster()
        {
            return Bits.Float(plugin.Call("faster", Bits.Of(0.5f)));
        }
    }
}
