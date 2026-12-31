using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>
    /// On a prefab that is a window, or a row of a list in one: which of its objects a script may fill, by name. It has data alone, so a prefab that you make next year finds it in the app of today.
    /// Never rename this class, its assembly or its fields after a release: prefabs know them by these names.
    /// </summary>
    public sealed class WindowParts : MonoBehaviour
    {
        [Serializable]
        public sealed class Part
        {
            public string Name = "";
            public GameObject Object;
        }

        [Tooltip(
            "What a script may fill or hear, by name. The menu of this component has Fill From Children: it takes each object below this one whose name begins with a small letter"
        )]
        public List<Part> Parts = new List<Part>();

        [Tooltip("For a window: a dark layer below it, and no touch gets through to what is behind")]
        public bool Dims = true;

        [Tooltip("For a window: the back key closes it")]
        public bool GoesBack = true;

#if UNITY_EDITOR
        /// <summary>Adds each object below this one whose name begins with a small letter, as "title" and not "Text (TMP)", which Unity itself gives. What is in the list already stays. A row with parts of its own is one part here, and what is in it belongs to the row.</summary>
        [ContextMenu("Fill From Children")]
        public void FillFromChildren()
        {
            UnityEditor.Undo.RecordObject(this, "Fill From Children");
            Parts.RemoveAll(p => p.Object == null);
            Add(transform);
            UnityEditor.EditorUtility.SetDirty(this);
            OnValidate();
        }

        void Add(Transform below)
        {
            for (int i = 0; i < below.childCount; i++)
            {
                Transform child = below.GetChild(i);
                if (
                    child.name.Length > 0
                    && char.IsLower(child.name[0])
                    && !Parts.Exists(p => p.Object == child.gameObject)
                )
                    Parts.Add(new Part { Name = child.name, Object = child.gameObject });
                if (child.GetComponent<WindowParts>() == null)
                    Add(child);
            }
        }

        // Unity calls it after each change in the Inspector.
        void OnValidate()
        {
            var names = new HashSet<string>();
            foreach (Part p in Parts)
                if (p.Name.Length > 0 && !names.Add(p.Name))
                    Debug.LogWarning(
                        name + " has two parts with the name " + p.Name + ": a script gets the first one",
                        this
                    );
        }
#endif
    }
}
