using System;
using System.Runtime.InteropServices;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// Finds ways through a level: Recast makes a mesh of the places where somebody can walk, and Detour finds the way: 340 KB, recast-navigation.wasm.wasm of the npm package @recast-navigation/wasm.
    /// Its functions have short names that are new in each version. names.py prints which is which, and the comments here have the long ones. The order of the calls is that of the package's own generateSoloNavMesh.
    /// </summary>
    sealed class Ways
    {
        /// <summary>Who walks there, in the units of the level.</summary>
        public sealed class Walker
        {
            public float Radius = 0.5f,
                Height = 2,
                /// <summary>The highest step that it can take.</summary>
                Climb = 0.4f,
                /// <summary>In degrees.</summary>
                Slope = 45,
                /// <summary>Recast looks at the level in cells of this size and half of it in height. Half of the size means four times the work.</summary>
                Cell = 0.25f;
        }

        // The most corners of a way, and the most polygons that it goes through.
        const int Most = 256;
        readonly Instance wasm;
        readonly long query,
            filter,
            reference,
            isOver,
            polygons,
            corners,
            flags,
            others,
            count;

        // Three places in the module: two that C# gives, and how far to look for the mesh.
        readonly int from,
            to,
            reach;

        /// <param name="vertices">x, y and z for each. y is up.</param>
        /// <param name="triangles">Three numbers of vertices for each, counter-clockwise when you look at the side that somebody walks on. A mesh of Unity has them the other way around, and z too: give -z, and leave the order.</param>
        public Ways(Module recast, float[] vertices, int[] triangles, Walker walker = null, Limits limits = null)
        {
            walker = walker ?? new Walker();
            // Of its six imports it uses one: emscripten_resize_heap.
            Imports imports = new Imports { MissingFunctionsTrap = true }.Add("a", "f", "i:i", c =>
                Emscripten.Grow(c.Memory, (uint)c.Int(0)) ? 1 : 0
            );
            wasm = new Instance(recast, imports, new Store(limits));
            wasm.Call("h"); // __wasm_call_ctors
            from = (int)wasm.Call("l", 36); // malloc
            to = from + 12;
            reach = from + 24;

            // Objects of the package that only hold functions, and one for messages and times, which stay off.
            long all = wasm.Call("Jo"), // Recast
                builder = wasm.Call("$p"), // DetourNavMeshBuilder
                context = wasm.Call("no", wasm.Call("fo")); // RecastBuildContext of a RecastBuildContextJsImpl
            wasm.Call("ro", context, 0); // enableTimer
            wasm.Call("oo", context, 0); // enableLog

            long points = wasm.Call("Qs"), // FloatArray
                numbers = wasm.Call("Or"), // IntArray
                kinds = wasm.Call("os"); // UnsignedCharArray
            wasm.Call("Rs", points, vertices.Length); // resize
            wasm.Memory.Write((int)wasm.Call("Ws", points), MemoryMarshal.AsBytes<float>(vertices)); // getDataPointer
            wasm.Call("Pr", numbers, triangles.Length);
            wasm.Memory.Write((int)wasm.Call("Ur", numbers), MemoryMarshal.AsBytes<int>(triangles));
            wasm.Call("ps", kinds, triangles.Length / 3);
            Bounds(vertices, triangles);

            float cell = walker.Cell,
                high = cell / 2;
            int width = Cells(0, cell),
                depth = Cells(2, cell),
                height = (int)Math.Ceiling(walker.Height / high),
                climb = (int)Math.Floor(walker.Climb / high),
                radius = (int)Math.Ceiling(walker.Radius / cell);
            long many = triangles.Length / 3,
                field = wasm.Call("rp", all); // allocHeightfield
            Good(wasm.Call("Mo", all, context, field, width, depth, from, to, F(cell), F(high)), "createHeightfield");
            wasm.Call("No", all, context, F(walker.Slope), points, triangles.Length, numbers, many, kinds); // markWalkableTriangles
            Good(
                wasm.Call("Po", all, context, points, triangles.Length, numbers, kinds, many, field, climb),
                "rasterizeTriangles"
            );
            wasm.Call("Bs", kinds); // destroy, and so the next two
            wasm.Call("bt", points);
            wasm.Call("$r", numbers);
            wasm.Call("Qo", all, context, climb, field); // filterLowHangingWalkableObstacles
            wasm.Call("Ro", all, context, height, climb, field); // filterLedgeSpans
            wasm.Call("So", all, context, height, field); // filterWalkableLowHeightSpans
            long open = wasm.Call("tp", all); // allocCompactHeightfield
            Good(wasm.Call("Uo", all, context, height, climb, field, open), "buildCompactHeightfield");
            wasm.Call("sp", all, field); // freeHeightfield
            Good(wasm.Call("Vo", all, context, radius, open), "erodeWalkableArea");
            Good(wasm.Call("_o", all, context, open), "buildDistanceField");
            Good(wasm.Call("$o", all, context, open, 0, 64, 400), "buildRegions");
            long edges = wasm.Call("xp", all), // allocContourSet
                mesh = wasm.Call("zp", all), // allocPolyMesh
                detail = wasm.Call("Bp", all); // allocPolyMeshDetail
            Good(wasm.Call("ip", all, context, open, F(1.3f), 12, edges, 1), "buildContours");
            Good(wasm.Call("jp", all, context, edges, 6, mesh), "buildPolyMesh");
            Good(wasm.Call("lp", all, context, mesh, open, F(cell * 6), F(high), detail), "buildPolyMeshDetail");
            wasm.Call("up", all, open); // freeCompactHeightfield
            wasm.Call("yp", all, edges); // freeContourSet
            // Each polygon where somebody can walk gets the flag 1, which the filter below looks at.
            for (long i = 0, n = wasm.Call("zh", mesh); i < n; i++) // npolys
            {
                wasm.Call("wh", mesh, i, 0); // areas
                wasm.Call("uh", mesh, i, 1); // flags
            }

            long make = wasm.Call("Rc"); // dtNavMeshCreateParams
            wasm.Call("aq", builder, make, mesh); // setPolyMeshCreateParams
            wasm.Call("bq", builder, make, detail); // setPolyMeshDetailCreateParams
            wasm.Call("Cd", make, F(height * high)); // walkableHeight
            wasm.Call("Ed", make, F(radius * cell)); // walkableRadius, which only its links for jumps use
            wasm.Call("Gd", make, F(climb * high)); // walkableClimb
            wasm.Call("Id", make, F(cell)); // cs
            wasm.Call("Kd", make, F(high)); // ch
            wasm.Call("Md", make, 1); // buildBvTree
            long result = wasm.Call("eq", builder, make); // createNavMeshData
            Good(wasm.Call("Wp", result), "createNavMeshData: is there a place to walk?");
            long ways = wasm.Call("Qi"); // NavMesh
            Good(wasm.Call("Si", ways, wasm.Call("Yp", result)), "initSolo");
            wasm.Call("_p", result);
            wasm.Call("dq", builder, make); // freeOffMeshConnections
            wasm.Call("Nd", make);
            wasm.Call("Ap", all, mesh); // freePolyMesh
            wasm.Call("Cp", all, detail); // freePolyMeshDetail
            wasm.Call("yo", context);

            query = wasm.Call("Pj"); // NavMeshQuery
            wasm.Call("Rj", query, ways, 2048); // init
            filter = wasm.Call("En"); // dtQueryFilter
            wasm.Call("In", filter, 0xFFFF); // setIncludeFlags
            wasm.Call("Kn", filter, 0); // setExcludeFlags
            reference = wasm.Call("yr"); // UnsignedIntRef
            isOver = wasm.Call("qr"); // BoolRef
            count = wasm.Call("ur"); // IntRef
            polygons = wasm.Call("as"); // UnsignedIntArray
            others = wasm.Call("as");
            corners = wasm.Call("Qs");
            flags = wasm.Call("os");
            wasm.Call("bs", polygons, Most);
            wasm.Call("bs", others, Most);
            wasm.Call("Rs", corners, Most * 3);
            wasm.Call("ps", flags, Most);
            Put(reach, 2, 4, 2);
        }

        /// <summary>The corners of the shortest way, x, y and z for each, the first at the start. When nobody can get there it ends as near as somebody can; without a place to walk near one of both it is empty.</summary>
        public float[] Find(float x, float y, float z, float toX, float toY, float toZ)
        {
            Put(from, x, y, z);
            Put(to, toX, toY, toZ);
            long first = Nearest(from),
                last = Nearest(to);
            // A status whose highest bit is set is an error.
            if (first == 0 || last == 0 || wasm.Call("Sj", query, first, last, from, to, filter, polygons, Most) < 0) // findPath
                return new float[0];
            if (wasm.Call("Vj", query, from, to, polygons, corners, flags, others, count, Most, 0) < 0) // findStraightPath
                return new float[0];
            int n = Math.Min((int)wasm.Call("vr", count), Most);
            return MemoryMarshal.Cast<byte, float>(wasm.Memory.Read((int)wasm.Call("Ws", corners), n * 12)).ToArray();
        }

        // The polygon near a place, or 0.
        long Nearest(int place)
        {
            long point = wasm.Call("di"); // Vec3
            long status = wasm.Call("Wj", query, place, reach, filter, reference, point, isOver); // findNearestPoly
            wasm.Call("li", point);
            return status < 0 ? 0 : wasm.Call("zr", reference);
        }

        static long F(float x)
        {
            return Bits.Of(x);
        }

        void Put(int at, float x, float y, float z)
        {
            wasm.Memory.Write(at, MemoryMarshal.AsBytes<float>(new[] { x, y, z }));
        }

        // The corners of the level, at from and to.
        void Bounds(float[] vertices, int[] triangles)
        {
            float[] least =  { float.MaxValue, float.MaxValue, float.MaxValue },
                most =  { float.MinValue, float.MinValue, float.MinValue };
            foreach (int one in triangles)
                for (int k = 0; k < 3; k++)
                {
                    least[k] = Math.Min(least[k], vertices[one * 3 + k]);
                    most[k] = Math.Max(most[k], vertices[one * 3 + k]);
                }
            Put(from, least[0], least[1], least[2]);
            Put(to, most[0], most[1], most[2]);
        }

        // How many cells the level has in x or z.
        int Cells(int axis, float cell)
        {
            float low = Bits.Float(wasm.Memory.ReadInt(from + axis * 4)),
                high = Bits.Float(wasm.Memory.ReadInt(to + axis * 4));
            return (int)((high - low) / cell + 0.5f);
        }

        static void Good(long isGood, string what)
        {
            if (((int)isGood & 0xFF) == 0)
                throw new InvalidOperationException("Recast could not do this: " + what);
        }
    }
}
