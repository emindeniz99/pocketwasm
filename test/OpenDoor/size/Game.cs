// A small game that knows nothing of plugins but how to start one. size.sh weighs the door in it.
using System;
using System.Collections;
using System.Collections.Generic;
using PocketWasm;
using UnityEngine;
using UnityEngine.UI;

public class ShopWindow : MonoBehaviour
{
    public static ShopWindow Current;

    [SerializeField]
    Text price;

    void Awake()
    {
        Current = this;
    }

    public void Open(string tab)
    {
        gameObject.SetActive(true);
        price.text = tab;
    }

    // No code calls it.
    public void OpenAt(int place) { }
}

public static class Inventory
{
    static readonly Dictionary<string, int> bag = new Dictionary<string, int>();

    public static void Add(string item, int count)
    {
        bag.TryGetValue(item, out int have);
        bag[item] = have + count;
    }

    public static int Count(string item)
    {
        return bag.TryGetValue(item, out int have) ? have : 0;
    }

    // No code calls it.
    public static void Clear()
    {
        bag.Clear();
    }
}

[Guest("game")]
public sealed partial class ForPlugins
{
    public int Coins => Inventory.Count("coin");
}

public class Main : MonoBehaviour
{
    public TextAsset Engine,
        Script;
    ScriptHost scripts;

    IEnumerator Start()
    {
        Inventory.Add("coin", 1);
        yield return new WaitForSeconds(1);
        transform.position = new Vector3(Inventory.Count("coin"), 0, 0);
        if (ShopWindow.Current != null)
            ShopWindow.Current.Open("start");
        scripts = new ScriptHost().Add(new ForPlugins());
#if DOOR
        scripts.Add(new PocketWasm.Samples.OpenDoor());
#endif
        var engine = new Instance(new Module(Engine.bytes), scripts.AddTo(new Imports()));
        scripts.Start(engine);
        scripts.Run(Script.text);
    }

    void Update()
    {
        scripts?.Update();
    }
}
