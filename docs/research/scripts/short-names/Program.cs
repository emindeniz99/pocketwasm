// short-names IN.dll OUT.dll: gives short names to everything in an assembly that is not public, to measure what the names cost in the metadata of IL2CPP.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

static class Program
{
	static int n;
	static string Next()
	{
		const string letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
		string s = ""; for (int i = n++; ; i = i / 52 - 1) { s = letters[i % 52] + s; if (i < 52) return s; }
	}

	static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> types) { foreach (var t in types) { yield return t; foreach (var u in All(t.NestedTypes)) yield return u; } }
	static bool Seen(TypeDefinition t) { return t.IsNested ? (t.IsNestedPublic || t.IsNestedFamily || t.IsNestedFamilyOrAssembly) && Seen(t.DeclaringType) : t.IsPublic; }

	static void Main(string[] a)
	{
		var module = ModuleDefinition.ReadModule(a[0], new ReaderParameters { InMemory = true });
		int types = 0, methods = 0, fields = 0, parameters = 0, letters = 0;
		foreach (var t in All(module.Types).ToList())
		{
			bool seen = Seen(t);
			// The numbers begin again in each type, so that names are shared: the metadata has each text once.
			n = 0;
			foreach (var f in t.Fields)
				if (!(seen && (f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly)) && !f.IsRuntimeSpecialName) { letters += f.Name.Length; f.Name = Next(); fields++; }
			n = 0;
			foreach (var m in t.Methods)
			{
				if (seen && (m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly)) continue;
				n = Math.Max(n, 0); int keep = n; n = 0;
				foreach (var p in m.Parameters) { letters += p.Name.Length; p.Name = Next(); parameters++; }
				n = keep;
				if (!m.IsConstructor && !m.IsVirtual && !m.IsRuntime && !m.IsPInvokeImpl) { letters += m.Name.Length; m.Name = Next(); methods++; }
			}
			foreach (var p in t.Properties)
				if (!seen || !((p.GetMethod ?? p.SetMethod).IsPublic)) { letters += p.Name.Length; p.Name = Next(); }
		}
		n = 0;
		foreach (var t in All(module.Types).ToList())
			if (!Seen(t) && t.Name != "<Module>" && !t.Name.Contains("`")) { letters += t.Name.Length; t.Name = Next(); if (!t.IsNested) t.Namespace = "PocketWasm"; types++; }
		module.Write(a[1]);
		Console.WriteLine(types + " types, " + methods + " methods, " + fields + " fields, " + parameters + " parameters, " + letters + " letters");
	}
}
