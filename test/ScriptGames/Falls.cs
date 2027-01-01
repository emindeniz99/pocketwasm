// A real physics engine in the place of Unity's, so that a game in 3D can be played without Unity: Jitter2, MIT, which NuGet brings for this test alone. Its numbers are not those of PhysX to the last digit. A level that can be won here in several ways can be won there too.
using System;
using System.Collections.Generic;
using System.Linq;
using Jitter2.Collision;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using UnityEngine;

sealed class Falls : IPhysics
{
    sealed class Body
    {
        public GameObject Of;
        public RigidBody In;
        public Rigidbody Unity;
        public readonly List<Collider> Forms = new List<Collider>();
        public Vector3 At;
        public Quaternion Turn;
        public Vector3 Speed,
            Spin; // as Unity's side had them last
        public JVector Before;
        public int Hits;
    }

    readonly Jitter2.World world = new Jitter2.World { SubstepCount = 2, EnableAuxiliaryContactPoints = true };
    readonly Dictionary<GameObject, Body> bodies = new Dictionary<GameObject, Body>();
    readonly Dictionary<RigidBodyShape, Collider> forms = new Dictionary<RigidBodyShape, Collider>();
    readonly List<(Body, Body)> met = new List<(Body, Body)>();

    public int Steps { get; private set; }

    public Falls()
    {
        world.Gravity = JVector.Zero;
        world.SolverIterations = (12, 4);
    }

    static JVector To(Vector3 v)
    {
        return new JVector(v.x, v.y, v.z);
    }

    static JQuaternion To(Quaternion q)
    {
        return new JQuaternion(q.x, q.y, q.z, q.w);
    }

    static bool Same(Vector3 a, Vector3 b)
    {
        return a.x == b.x && a.y == b.y && a.z == b.z;
    }

    static bool Same(Quaternion a, Quaternion b)
    {
        return a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
    }

    static RigidBodyShape Form(Collider c)
    {
        switch (c)
        {
            case BoxCollider box:
                return new BoxShape(box.size.x, box.size.y, box.size.z);
            case SphereCollider ball:
                return new SphereShape(ball.radius);
            default:
                // Each corner once: the picture has it once for each side.
                return new PointCloudShape(((MeshCollider)c).sharedMesh.vertices.Distinct().Select(To).ToList());
        }
    }

    void Sync()
    {
        foreach (Body b in bodies.Values.ToArray())
            if (b.Of == null || b.Forms.Any(f => f == null || !f.enabled))
            {
                foreach (RigidBodyShape one in b.In.Shapes)
                    forms.Remove(one);
                world.Remove(b.In);
                bodies.Remove(b.Of);
                foreach (Collider f in b.Forms)
                    if (f != null)
                        f.Engine = null;
            }
        foreach (
            Collider c in UnityEngine.Scene.All.OfType<Collider>().Where(c => c.Engine == null && c.enabled).ToArray()
        )
        {
            Rigidbody unity = c.attachedRigidbody;
            GameObject of = unity != null ? unity.gameObject : c.gameObject;
            if (!bodies.TryGetValue(of, out Body b))
            {
                bodies[of] = b = new Body { Of = of, In = world.CreateRigidBody() };
                b.In.Tag = b;
                b.In.DeactivationTime = TimeSpan.FromSeconds(0.5);
                b.In.DeactivationVelocity = (0.12f, 0.12f);
                b.In.Damping = (0.0005f, 0.002f);
                b.In.BeginCollide += a =>
                {
                    if (a.Body1 == b.In)
                        met.Add((b, (Body)a.Body2.Tag));
                };
                Place(b);
            }
            RigidBodyShape form = Form(c);
            if (of != c.gameObject)
                form = new TransformedShape(
                    form,
                    To(c.transform.localPosition),
                    JMatrix.CreateFromQuaternion(To(c.transform.localRotation))
                );
            forms[form] = c;
            b.In.AddShape(form);
            b.Forms.Add(c);
            c.Engine = b;
        }
        foreach (Body b in bodies.Values)
        {
            Rigidbody unity = b.Of.GetComponent<Rigidbody>();
            if (unity != b.Unity || b.Unity == null && b.In.MotionType == MotionType.Dynamic)
            {
                b.Unity = unity;
                b.In.MotionType = unity == null ? MotionType.Static : MotionType.Dynamic;
            }
            b.In.Friction = b.Forms[0].sharedMaterial.staticFriction;
            b.In.Restitution = b.Forms[0].sharedMaterial.bounciness;
            if (unity == null)
            {
                if (!Same(b.At, b.Of.transform.localPosition) || !Same(b.Turn, b.Of.transform.localRotation))
                    Place(b);
                continue;
            }
            if (unity.isKinematic && b.In.MotionType != MotionType.Kinematic)
                b.In.MotionType = MotionType.Kinematic;
            if (!unity.isKinematic && Math.Abs(b.In.Mass - unity.mass) > unity.mass * 0.001f)
                b.In.SetMassInertia(unity.mass);
            if (unity.isKinematic)
            {
                // To the place in one step, as MovePosition does.
                b.In.Velocity = (To(b.Of.transform.localPosition) - b.In.Position) * 60;
                continue;
            }
            if (!Same(b.At, b.Of.transform.localPosition) || !Same(b.Turn, b.Of.transform.localRotation))
                Place(b);
            if (!Same(b.Speed, unity.velocity) || !Same(b.Spin, unity.angularVelocity))
            {
                b.In.Velocity = To(unity.velocity);
                b.In.AngularVelocity = To(unity.angularVelocity);
                b.In.SetActivationState(true);
            }
            if (unity.IsAsleep == b.In.IsActive)
                b.In.SetActivationState(!unity.IsAsleep);
        }
    }

    static void Place(Body b)
    {
        b.At = b.Of.transform.localPosition;
        b.Turn = b.Of.transform.localRotation;
        b.In.Position = To(b.At);
        b.In.Orientation = To(b.Turn);
    }

    public void Simulate(float step)
    {
        Steps++;
        Sync();
        foreach (Body b in bodies.Values)
        {
            b.Before = b.In.Velocity;
            if (b.Unity != null && !b.Unity.isKinematic && b.In.IsActive)
                b.In.Velocity += To(b.Unity.Pull) * step;
        }
        met.Clear();
        world.Step(step, false);
        foreach (Body b in bodies.Values)
        {
            if (b.Unity == null)
                continue;
            b.At = new Vector3(b.In.Position.X, b.In.Position.Y, b.In.Position.Z);
            b.Turn = new Quaternion(b.In.Orientation.X, b.In.Orientation.Y, b.In.Orientation.Z, b.In.Orientation.W);
            b.Of.transform.localPosition = b.At;
            b.Of.transform.localRotation = b.Turn;
            b.Unity.velocity = b.Speed = new Vector3(b.In.Velocity.X, b.In.Velocity.Y, b.In.Velocity.Z);
            b.Unity.angularVelocity = b.Spin = new Vector3(
                b.In.AngularVelocity.X,
                b.In.AngularVelocity.Y,
                b.In.AngularVelocity.Z
            );
            b.Unity.IsAsleep = !b.In.IsActive;
        }
        foreach ((Body one, Body other) in met)
        {
            Body light =
                one.Unity == null || one.Unity.isKinematic ? other
                : other.Unity == null || other.Unity.isKinematic || one.Unity.mass < other.Unity.mass ? one
                : other;
            float hard = (light.In.Velocity - light.Before - To(light.Unity.Pull) * step).Length() * light.Unity.mass;
            Tell(one, other, hard);
            Tell(other, one, hard);
        }
    }

    static void Tell(Body to, Body of, float hard)
    {
        Collider mine = to.Forms[0],
            its = of.Forms[0];
        var c = new Collision
        {
            collider = its,
            rigidbody = of.Unity,
            impulse = new Vector3(0, hard, 0),
        };
        c.First = new ContactPoint { thisCollider = mine };
        foreach (
            MonoBehaviour b in UnityEngine.Scene.All.OfType<MonoBehaviour>().Where(x => x.gameObject == to.Of).ToArray()
        )
            b.GetType()
                .GetMethod(
                    "OnCollisionEnter",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                )
                ?.Invoke(b, new object[] { c });
    }

    public bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit)
    {
        Sync();
        hit = new RaycastHit();
        JVector from = To(origin),
            along = To(direction);
        if (!world.DynamicTree.RayCast(from, along, null, null, out IDynamicTreeProxy met, out _, out float far))
            return false;
        JVector at = from + along * far;
        hit = new RaycastHit { point = new Vector3(at.X, at.Y, at.Z), collider = forms[(RigidBodyShape)met] };
        return true;
    }
}
