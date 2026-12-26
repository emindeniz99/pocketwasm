using System.Runtime.CompilerServices; using UnityEngine;
// Four numbers that il2cpp writes into C++. A hook that comes in time changes its own: ..0N becomes ..9N.
public static class Probe
{
    [MethodImpl(MethodImplOptions.NoInlining)] static int Project() { return 1234501; }
    [MethodImpl(MethodImplOptions.NoInlining)] static int Cache() { return 1234502; }
    [MethodImpl(MethodImplOptions.NoInlining)] static int Tool() { return 1234503; }
    [MethodImpl(MethodImplOptions.NoInlining)] static int Source() { return 5550000; }
    [RuntimeInitializeOnLoadMethod] static void Begin() { Debug.Log("PROBE " + Application.unityVersion + " project " + Project() + " cache " + Cache() + " tool " + Tool() + " source " + Source()); }
}
