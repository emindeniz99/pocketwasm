#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples.Events
{
    /// <summary>Unity's own font has no thick letters, and Bold makes them thicker by one point of the screen: enough for small ones only. This draws a large text four times more, a little beside itself, so that its letters are thicker. Outline of Unity UI does this in one colour, which stays when a script gives the text another.</summary>
    sealed class Thick : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            float scale = graphic.canvas.scaleFactor,
                by = (((Text)graphic).fontSize * scale - 23) / 40 / scale;
            if (by <= 0)
                return;
            var all = new List<UIVertex>();
            mesh.GetUIVertexStream(all);
            int count = all.Count;
            for (int i = 0; i < 4 * count; i++)
            {
                UIVertex v = all[i % count];
                Vector3 at = v.position;
                v.position = new Vector3(
                    at.x + (i / count % 2 == 0 ? by : -by),
                    at.y + (i / count < 2 ? by : -by),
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
