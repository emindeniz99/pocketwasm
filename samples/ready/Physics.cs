using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// Physics in 2D whose results are the same to the last bit on every device: 2.4 MB, rapier_wasm2d_bg.wasm of the npm package @dimforge/rapier2d.
    /// Its exports have names and take addresses and numbers. Of its 29 imports it needs a few here: one puts a number into an array, the others are for a clock.
    /// </summary>
    sealed class Physics
    {
        readonly Instance wasm;
        readonly long pipeline,
            gravity,
            settings,
            islands,
            broad,
            narrow,
            bodies,
            colliders,
            soft,
            joints,
            articulations,
            ccd,
            zero,
            straight;
        readonly float[] two = new float[2];

        public Physics(Module rapier, float gravityX, float gravityY, Limits limits = null)
        {
            var imports = new Imports { MissingFunctionsTrap = true };
            // The other end of the name is a number that wasm-bindgen gives it, new in each version.
            // Module and name, two for each.
            string[] names = rapier.ImportNames;
            for (int i = 1; i < names.Length; i += 2)
            {
                string name = names[i];
                if (name.StartsWith("__wbg_set_index_", StringComparison.Ordinal))
                    imports.Add(names[i - 1], name, "iif:", Take);
                // It measures how long its steps take, with the clock of a browser: an object of another object. One number does for both.
                else if (name.StartsWith("__wbg_now_", StringComparison.Ordinal))
                    imports.Add(names[i - 1], name, "i:d", c => Bits.Of(DateTime.UtcNow.TimeOfDay.TotalMilliseconds));
                else if (
                    name.StartsWith("__wbg_static_accessor_", StringComparison.Ordinal)
                    || name.StartsWith("__wbg_performance_", StringComparison.Ordinal)
                    || name == "__wbindgen_object_clone_ref"
                )
                    imports.Add(names[i - 1], name, null, c => 1);
                else if (
                    name == "__wbindgen_object_drop_ref"
                    || name.StartsWith("__wbg___wbindgen_is_undefined_", StringComparison.Ordinal)
                )
                    imports.Add(names[i - 1], name, null, c => 0);
            }
            wasm = new Instance(rapier, imports, new Store(limits));
            gravity = wasm.Call("rawvector_new", Bits.Of(gravityX), Bits.Of(gravityY));
            zero = wasm.Call("rawvector_new", 0, 0);
            straight = wasm.Call("rawrotation_identity");
            settings = wasm.Call("rawintegrationparameters_new");
            islands = wasm.Call("rawislandmanager_new");
            broad = wasm.Call("rawbroadphase_new");
            narrow = wasm.Call("rawnarrowphase_new");
            bodies = wasm.Call("rawrigidbodyset_new");
            colliders = wasm.Call("rawcolliderset_new");
            soft = wasm.Call("rawsoftbodyset_new");
            joints = wasm.Call("rawimpulsejointset_new");
            articulations = wasm.Call("rawmultibodyjointset_new");
            ccd = wasm.Call("rawccdsolver_new");
            pipeline = wasm.Call("rawphysicspipeline_new");
        }

        long Take(Call c)
        {
            two[c.Int(1)] = Bits.Float(c.Long(2));
            return 0;
        }

        /// <summary>A box or, without a height, a ball. What it gives is its number. One that is fixed never moves.</summary>
        public long Add(float x, float y, float width, float height = 0, bool isFixed = false, float bounce = 0)
        {
            long at = wasm.Call("rawvector_new", Bits.Of(x), Bits.Of(y)),
                one = Bits.Of(1f),
                yes = 1,
                no = 0;
            long body = wasm.Call(
                "rawrigidbodyset_createRigidBody",
                bodies,
                yes,
                at,
                straight,
                /* gravity */one, /* more mass */
                0,
                no,
                zero, /* speed */
                zero,
                0,
                0,
                /* may move and turn */yes,
                yes,
                yes, /* damping */
                0,
                0,
                isFixed ? 1 : 0,
                /* may sleep */yes,
                no,
                0,
                no,
                0,
                0,
                0
            );
            long shape =
                height > 0
                    ? wasm.Call("rawshape_cuboid", Bits.Of(width / 2), Bits.Of(height / 2))
                    : wasm.Call("rawshape_ball", Bits.Of(width / 2));
            // It gives its number in memory: 16 bytes that it wants on its stack.
            long to = wasm.Call("__wbindgen_add_to_stack_pointer", -16);
            wasm.Call(
                "rawcolliderset_createCollider",
                to,
                colliders,
                yes,
                shape,
                zero,
                straight,
                /* its mass from its size */0,
                0,
                zero,
                0, /* density */
                one, /* friction */
                Bits.Of(0.5f),
                Bits.Of(bounce),
                0,
                0,
                no,
                /* it meets all others */0xFFFFFFFF,
                0xFFFFFFFF,
                15,
                0,
                0,
                0,
                0,
                yes,
                body,
                bodies
            );
            wasm.Call("__wbindgen_add_to_stack_pointer", 16);
            wasm.Call("__wbg_rawvector_free", at, 0);
            wasm.Call("__wbg_rawshape_free", shape, 0);
            return body;
        }

        /// <summary>A step of 1/60 second.</summary>
        public void Step()
        {
            wasm.Call(
                "rawphysicspipeline_step",
                pipeline,
                gravity,
                settings,
                islands,
                broad,
                narrow,
                bodies,
                colliders,
                soft,
                joints,
                articulations,
                ccd
            );
        }

        public void Place(long body, out float x, out float y, out float angle)
        {
            // The array is the only thing of C# that the module sees, so any number names it.
            wasm.Call("rawrigidbodyset_rbTranslation", bodies, body, 1);
            x = two[0];
            y = two[1];
            angle = Bits.Float(wasm.Call("rawrigidbodyset_rbRotation", bodies, body));
        }
    }
}
