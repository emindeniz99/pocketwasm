#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;

namespace PocketWasm.Samples.Games
{
    // The forms of solid things as corners and sides, for the picture and for the physics. Each side has corners of its own, so that it is flat. It knows nothing of Unity.
    sealed class Form
    {
        // Lists of my own: List of float and of int would be machine code of .NET once more.
        public float[] Places = new float[96], // x, y, z
            Outs = new float[96], // the direction out of the side
            Dark = new float[32]; // what metal a barrel has around it: 1, and 0 elsewhere
        public int[] Sides = new int[96]; // three corners each, to the right around as seen from outside
        public int Count, // corners
            SideCount; // numbers in Sides

        int around = 12;

        public static Form Of(SolidForm name, float wide, float high, float deep)
        {
            // A table has more sides than a barrel.
            var f = new Form { around = wide > 2 ? 36 : 12 };
            float w = wide / 2,
                h = high / 2,
                d = deep / 2,
                // An edge that is cut off takes the light, and is as broad on a large thing as on a small one.
                edge = Math.Min(0.04f, Math.Min(w, Math.Min(h, d)) * 0.35f);
            if (name == SolidForm.Box)
                f.Box(w, h, d, edge);
            else if (name == SolidForm.Ball)
                f.Ball(w, h, d, 2);
            else if (name == SolidForm.Rock)
                f.Ball(w, h, d, 1);
            else if (name == SolidForm.Cone)
                f.Rings(w, d, new[] { -h, 1, -h + edge, 1, h, 0.02f }, null);
            else if (name == SolidForm.Barrel)
                f.Rings(
                    w,
                    d,
                    new[]
                    {
                        -h,
                        0.78f,
                        -h * 0.72f,
                        0.9f,
                        -h * 0.55f,
                        0.94f,
                        0,
                        1,
                        h * 0.55f,
                        0.94f,
                        h * 0.72f,
                        0.9f,
                        h,
                        0.78f,
                    },
                    new[] { 0f, 1, 0, 0, 1, 0 }
                );
            else
            {
                float small = 1 - edge / Math.Max(w, d);
                f.Rings(w, d, new[] { -h, small, -h + edge, 1, h - edge, 1, h, small }, null);
            }
            return f;
        }

        void Corner(float x, float y, float z, float outX, float outY, float outZ, float dark)
        {
            if (Count == Dark.Length)
            {
                Array.Resize(ref Places, Count * 6);
                Array.Resize(ref Outs, Count * 6);
                Array.Resize(ref Dark, Count * 2);
            }
            int at = Count * 3;
            Places[at] = x;
            Places[at + 1] = y;
            Places[at + 2] = z;
            Outs[at] = outX;
            Outs[at + 1] = outY;
            Outs[at + 2] = outZ;
            Dark[Count++] = dark;
        }

        // A flat side of some corners around the middle of the form, which is inside. Their order does not matter: the side looks away from the middle.
        void Side(float dark, params float[] p)
        {
            float aX = p[3] - p[0],
                aY = p[4] - p[1],
                aZ = p[5] - p[2],
                bX = p[6] - p[0],
                bY = p[7] - p[1],
                bZ = p[8] - p[2],
                x = aY * bZ - aZ * bY,
                y = aZ * bX - aX * bZ,
                z = aX * bY - aY * bX,
                far = (float)Math.Sqrt(x * x + y * y + z * z);
            if (far < 1e-9f)
                return;
            bool isIn = x * p[0] + y * p[1] + z * p[2] < 0;
            far = isIn ? -far : far;
            int first = Count,
                n = p.Length / 3;
            for (int i = 0; i < p.Length; i += 3)
                Corner(p[i], p[i + 1], p[i + 2], x / far, y / far, z / far, dark);
            for (int i = 1; i + 1 < n; i++)
            {
                if (SideCount + 3 > Sides.Length)
                    Array.Resize(ref Sides, Sides.Length * 2);
                Sides[SideCount] = first;
                Sides[SideCount + 1] = first + (isIn ? i + 1 : i);
                Sides[SideCount + 2] = first + (isIn ? i : i + 1);
                SideCount += 3;
            }
        }

        void Box(float w, float h, float d, float e)
        {
            // Six sides, twelve edges and eight corners.
            foreach (int s in new[] { -1, 1 })
            {
                Side(0, s * w, -h + e, -d + e, s * w, h - e, -d + e, s * w, h - e, d - e, s * w, -h + e, d - e);
                Side(0, -w + e, s * h, -d + e, w - e, s * h, -d + e, w - e, s * h, d - e, -w + e, s * h, d - e);
                Side(0, -w + e, -h + e, s * d, w - e, -h + e, s * d, w - e, h - e, s * d, -w + e, h - e, s * d);
                foreach (int t in new[] { -1, 1 })
                {
                    float x = s * w,
                        y = t * h,
                        inX = s * (w - e),
                        inY = t * (h - e);
                    Side(0, x, inY, -d + e, x, inY, d - e, inX, y, d - e, inX, y, -d + e);
                    float z = t * d,
                        inZ = t * (d - e);
                    Side(0, x, -h + e, inZ, x, h - e, inZ, inX, h - e, z, inX, -h + e, z);
                    float up = s * h,
                        inUp = s * (h - e);
                    Side(0, -w + e, up, inZ, w - e, up, inZ, w - e, inUp, z, -w + e, inUp, z);
                    foreach (int u in new[] { -1, 1 })
                        Side(0, x, inY, u * (d - e), inX, y, u * (d - e), inX, inY, u * d);
                }
            }
        }

        // What a lathe makes: for each ring its height and its part of the whole width.
        void Rings(float w, float d, float[] rings, float[] dark)
        {
            int n = rings.Length / 2;
            var x = new float[around];
            var z = new float[around];
            for (int i = 0; i < around; i++)
            {
                x[i] = (float)Math.Cos((i + 0.5) * 2 * Math.PI / around) * w;
                z[i] = (float)Math.Sin((i + 0.5) * 2 * Math.PI / around) * d;
            }
            for (int r = 0; r + 1 < n; r++)
            {
                float y = rings[r * 2],
                    part = rings[r * 2 + 1],
                    nextY = rings[r * 2 + 2],
                    next = rings[r * 2 + 3];
                for (int i = 0; i < around; i++)
                {
                    int k = (i + 1) % around;
                    Side(
                        dark == null ? 0 : dark[r],
                        x[i] * part,
                        y,
                        z[i] * part,
                        x[k] * part,
                        y,
                        z[k] * part,
                        x[k] * next,
                        nextY,
                        z[k] * next,
                        x[i] * next,
                        nextY,
                        z[i] * next
                    );
                }
            }
            foreach (int r in new[] { 0, n - 1 })
            {
                var lid = new float[around * 3];
                for (int i = 0; i < around; i++)
                {
                    lid[i * 3] = x[i] * rings[r * 2 + 1];
                    lid[i * 3 + 1] = rings[r * 2];
                    lid[i * 3 + 2] = z[i] * rings[r * 2 + 1];
                }
                Side(0, lid);
            }
        }

        // A body of 20 triangles, and each of them cut into four as often as wanted.
        void Ball(float w, float h, float d, int cuts)
        {
            const float a = 0.5257311f,
                b = 0.8506508f;
            float[] p =
            {
                -a,
                0,
                b,
                a,
                0,
                b,
                -a,
                0,
                -b,
                a,
                0,
                -b,
                0,
                b,
                a,
                0,
                b,
                -a,
                0,
                -b,
                a,
                0,
                -b,
                -a,
                b,
                a,
                0,
                -b,
                a,
                0,
                b,
                -a,
                0,
                -b,
                -a,
                0,
            };
            int[] t =
            {
                0,
                4,
                1,
                0,
                9,
                4,
                9,
                5,
                4,
                4,
                5,
                8,
                4,
                8,
                1,
                8,
                10,
                1,
                8,
                3,
                10,
                5,
                3,
                8,
                5,
                2,
                3,
                2,
                7,
                3,
                7,
                10,
                3,
                7,
                6,
                10,
                7,
                11,
                6,
                11,
                0,
                6,
                0,
                1,
                6,
                6,
                1,
                10,
                9,
                0,
                11,
                9,
                11,
                2,
                9,
                2,
                5,
                7,
                2,
                11,
            };
            for (int i = 0; i < t.Length; i += 3)
                Cut(
                    new[] { p[t[i] * 3], p[t[i] * 3 + 1], p[t[i] * 3 + 2] },
                    new[] { p[t[i + 1] * 3], p[t[i + 1] * 3 + 1], p[t[i + 1] * 3 + 2] },
                    new[] { p[t[i + 2] * 3], p[t[i + 2] * 3 + 1], p[t[i + 2] * 3 + 2] },
                    w,
                    h,
                    d,
                    cuts
                );
        }

        void Cut(float[] a, float[] b, float[] c, float w, float h, float d, int cuts)
        {
            if (cuts == 0)
            {
                Side(0, a[0] * w, a[1] * h, a[2] * d, b[0] * w, b[1] * h, b[2] * d, c[0] * w, c[1] * h, c[2] * d);
                return;
            }
            float[] ab = Half(a, b),
                bc = Half(b, c),
                ca = Half(c, a);
            Cut(a, ab, ca, w, h, d, cuts - 1);
            Cut(ab, b, bc, w, h, d, cuts - 1);
            Cut(ca, bc, c, w, h, d, cuts - 1);
            Cut(ab, bc, ca, w, h, d, cuts - 1);
        }

        static float[] Half(float[] a, float[] b)
        {
            float x = a[0] + b[0],
                y = a[1] + b[1],
                z = a[2] + b[2],
                far = (float)Math.Sqrt(x * x + y * y + z * z);
            return new[] { x / far, y / far, z / far };
        }

        // A ball has round light, though its sides are flat.
        public void Smooth()
        {
            for (int i = 0; i < Count * 3; i += 3)
            {
                float far = (float)
                    Math.Sqrt(Places[i] * Places[i] + Places[i + 1] * Places[i + 1] + Places[i + 2] * Places[i + 2]);
                for (int k = 0; k < 3; k++)
                    Outs[i + k] = Places[i + k] / far;
            }
        }
    }
}
#endif
