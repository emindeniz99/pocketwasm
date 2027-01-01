#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples.Events
{
    /// <summary>Draws a text four times more, a little beside itself, so that its letters are thicker. Outline of Unity UI does this in one colour, which stays when a script gives the text another.</summary>
    sealed class Thick : BaseMeshEffect
    {
        public float By;

        public override void ModifyMesh(VertexHelper mesh)
        {
            var all = new List<UIVertex>();
            mesh.GetUIVertexStream(all);
            int count = all.Count;
            for (int i = 0; i < 4 * count; i++)
            {
                UIVertex v = all[i % count];
                Vector3 at = v.position;
                v.position = new Vector3(
                    at.x + (i / count % 2 == 0 ? By : -By),
                    at.y + (i / count < 2 ? By : -By),
                    at.z
                );
                all.Add(v);
            }
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(all);
        }
    }
}
#endif
