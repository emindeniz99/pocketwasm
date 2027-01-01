// What UnityStub.cs lacks for the 3D part of the sample Script Games: the names of Unity's physics. Nothing falls here. test/ScriptGames puts a real physics engine behind Physics.Outside.
#if WASM_SAMPLE_PHYSICS
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    public interface IPhysics
    {
        void Simulate(float step);
        bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit);
    }

    public partial struct Vector3
    {
        public float magnitude
        {
            get { return MathF.Sqrt(x * x + y * y + z * z); }
        }

        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
    }

    public partial struct Quaternion
    {
        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z
            );
        }

        // z, then x, then y, as Unity does.
        public static Quaternion Euler(float x, float y, float z)
        {
            return About(0, 1, 0, y) * About(1, 0, 0, x) * About(0, 0, 1, z);
        }

        static Quaternion About(float x, float y, float z, float degrees)
        {
            float half = degrees * MathF.PI / 360,
                sin = MathF.Sin(half);
            return new Quaternion(x * sin, y * sin, z * sin, MathF.Cos(half));
        }

        // Without the way of a circle, which nobody sees between two steps.
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            float same = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0 ? -1 : 1,
                x = a.x + (b.x * same - a.x) * t,
                y = a.y + (b.y * same - a.y) * t,
                z = a.z + (b.z * same - a.z) * t,
                w = a.w + (b.w * same - a.w) * t,
                far = MathF.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x / far, y / far, z / far, w / far);
        }
    }

    public static partial class Mathf
    {
        public const float Rad2Deg = 180 / MathF.PI;

        public static float Atan(float f)
        {
            return MathF.Atan(f);
        }
    }

    public partial class Mesh
    {
        public Vector3[] normals { get; set; }

        public void SetUVs(int channel, List<Vector3> uvs) { }
    }

    public partial class Material
    {
        public int renderQueue { get; set; }

        public void SetColor(string name, Color value) { }

        public void SetFloat(string name, float value) { }

        public void SetVector(string name, Vector4 value) { }
    }

    public class MaterialPropertyBlock
    {
        public void SetColor(string name, Color value) { }
    }

    public partial class MeshRenderer
    {
        public bool enabled { get; set; } = true;

        public void SetPropertyBlock(MaterialPropertyBlock properties) { }
    }

    public partial class Camera
    {
        public float fieldOfView { get; set; }
        public float nearClipPlane { get; set; }
        public float farClipPlane { get; set; }
    }

    public class PhysicsMaterial : Object
    {
        public float bounciness { get; set; }
        public float dynamicFriction { get; set; }
        public float staticFriction { get; set; }
    }

    public class PhysicMaterial : PhysicsMaterial { }

    public enum CollisionDetectionMode
    {
        Discrete,
        Continuous,
        ContinuousDynamic,
    }

    public enum ForceMode
    {
        Force,
        Acceleration = 5,
        Impulse = 1,
        VelocityChange,
    }

    public class Rigidbody : Component
    {
        public object Engine; // not in Unity: what stands for it in the engine
        public bool IsAsleep;
        public Vector3 Pull;
        public bool isKinematic { get; set; }
        public bool useGravity { get; set; } = true;
        public int solverIterations { get; set; }
        public float maxAngularVelocity { get; set; }
        public CollisionDetectionMode collisionDetectionMode { get; set; }
        public float mass { get; set; } = 1;
        public Vector3 velocity { get; set; }
        public Vector3 linearVelocity
        {
            get { return velocity; }
            set { velocity = value; }
        }
        public Vector3 angularVelocity { get; set; }

        public void AddForce(Vector3 force, ForceMode mode)
        {
            Pull = force;
        }

        public void MovePosition(Vector3 position)
        {
            transform.localPosition = position;
        }

        public bool IsSleeping()
        {
            return IsAsleep;
        }

        public void Sleep()
        {
            IsAsleep = true;
            velocity = angularVelocity = new Vector3();
        }

        public void WakeUp()
        {
            IsAsleep = false;
        }
    }

    public class Collider : Component
    {
        public object Engine; // not in Unity
        public bool enabled { get; set; } = true;
        public PhysicsMaterial sharedMaterial { get; set; }
        public Rigidbody attachedRigidbody
        {
            get
            {
                for (Transform t = transform; t != null; t = t.parent)
                    if (t.gameObject.GetComponent<Rigidbody>() is Rigidbody body)
                        return body;
                return null;
            }
        }
    }

    public class BoxCollider : Collider
    {
        public Vector3 size { get; set; }
    }

    public class SphereCollider : Collider
    {
        public float radius { get; set; }
    }

    public class MeshCollider : Collider
    {
        public bool convex { get; set; }
        public Mesh sharedMesh { get; set; }
    }

    public struct RaycastHit
    {
        public Vector3 point { get; set; }
        public Collider collider { get; set; }
    }

    public struct ContactPoint
    {
        public Collider thisCollider { get; set; }
    }

    public class Collision
    {
        public ContactPoint First;
        public Collider collider { get; set; }
        public Rigidbody rigidbody { get; set; }
        public Vector3 impulse { get; set; }

        public ContactPoint GetContact(int index)
        {
            return First;
        }
    }

    public static class Physics
    {
        public static IPhysics Outside;

        public static void SyncTransforms() { }
    }

    public struct PhysicsScene
    {
        public void Simulate(float step)
        {
            Physics.Outside?.Simulate(step);
        }

        public bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance)
        {
            hitInfo = new RaycastHit();
            return Physics.Outside != null && Physics.Outside.Raycast(origin, direction, out hitInfo);
        }
    }

    public static class PhysicsSceneExtensions
    {
        public static PhysicsScene GetPhysicsScene(this UnityEngine.SceneManagement.Scene scene)
        {
            return new PhysicsScene();
        }
    }
}

namespace UnityEngine.SceneManagement
{
    [Flags]
    public enum LocalPhysicsMode
    {
        None,
        Physics2D,
        Physics3D,
    }

    public struct CreateSceneParameters
    {
        public CreateSceneParameters(LocalPhysicsMode physicsMode) { }
    }

    public partial struct Scene
    {
        public bool isLoaded
        {
            get { return true; }
        }
    }

    public static partial class SceneManager
    {
        public static Scene CreateScene(string sceneName, CreateSceneParameters parameters)
        {
            return new Scene();
        }

        public static void MoveGameObjectToScene(GameObject go, Scene scene) { }

        public static AsyncOperation UnloadSceneAsync(Scene scene)
        {
            return null;
        }
    }
}
#endif
