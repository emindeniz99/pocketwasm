#nullable disable
#if UNITY_5_3_OR_NEWER
// The things of events in a scene of Unity. Put it on an object, name the places, and let your game hand the four calls of IEventStage on to it: tools/scripts/docs/building-blocks.md, group 8.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    public class UnityStage : MonoBehaviour, IEventStage
    {
        [Tooltip("Where events may put things. An event asks for the name of the object")]
        public Transform[] places = new Transform[0];

        sealed class Thing
        {
            public GameObject Object;
            public int Moves;
        }

        readonly Dictionary<object, Thing> things = new Dictionary<object, Thing>();

        /// <summary>A prefab in Resources/events. Override it for Addressables or an AssetBundle from your server: check such a file as you check a module, and remember that it brings no new C#.</summary>
        protected virtual void Bring(string asset, Action<GameObject> answer)
        {
            answer(Resources.Load<GameObject>("events/" + asset));
        }

        Transform Place(string name)
        {
            foreach (Transform one in places)
                if (one != null && one.name == name)
                    return one;
            return null;
        }

        public void Put(object thing, string asset, string place, Action touched, Action<bool> answer)
        {
            if (Place(place) == null)
            {
                Debug.LogWarning("an event wants a place that is not there: " + place);
                answer(false);
                return;
            }
            Bring(asset, prefab =>
            {
                // The scene may have gone while it was loading.
                Transform at = this == null ? null : Place(place);
                if (prefab == null || at == null)
                {
                    Debug.LogWarning("an event wants a thing that is not there: " + asset);
                    answer(false);
                    return;
                }
                GameObject one = Instantiate(prefab, at);
                one.AddComponent<EventThing>().Touched = touched;
                things[thing] = new Thing { Object = one };
                answer(true);
            });
        }

        public void Move(object thing, string place, double seconds)
        {
            Transform to = Place(place);
            if (to != null && things.TryGetValue(thing, out Thing one) && one.Object != null)
                StartCoroutine(Go(one, to, (float)seconds));
        }

        IEnumerator Go(Thing one, Transform to, float seconds)
        {
            // A second move ends this one.
            int mine = ++one.Moves;
            Transform it = one.Object.transform;
            Vector3 from = it.position;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                it.position = Vector3.Lerp(from, to.position, t / seconds);
                yield return null;
                if (one.Object == null || to == null || one.Moves != mine)
                    yield break;
            }
            it.position = to.position;
            it.SetParent(to, true);
        }

        public void Play(object thing, string animation)
        {
            if (!things.TryGetValue(thing, out Thing one) || one.Object == null)
                return;
            var animator = one.Object.GetComponentInChildren<Animator>();
            if (animator != null)
                animator.Play(animation);
        }

        public void TakeAway(object thing)
        {
            if (!things.TryGetValue(thing, out Thing one))
                return;
            things.Remove(thing);
            if (one.Object != null)
                Destroy(one.Object);
        }
    }

    /// <summary>Hears a touch, when the prefab has a collider and the game the old input. With the new one, call Touched from your own code.</summary>
    public class EventThing : MonoBehaviour
    {
        public Action Touched;

        void OnMouseUpAsButton()
        {
            Touched?.Invoke();
        }
    }
}
#endif
