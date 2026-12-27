using System.Linq;
using UnityEditor;
using UnityEngine;
public static class Menus
{
    public static void Say()
    {
        foreach (string top in new[] { "Window", "Edit", "Tools", "Component/Scripts", "Assets/Create" })
            Debug.Log("WALK menus " + top + ": " + string.Join(" ; ", Unsupported.GetSubmenus(top).Where(m => m.Contains("Package") || m.Contains("Project Settings") || m.Contains("WebAssembly") || m.Contains("Shop"))));
    }
}
