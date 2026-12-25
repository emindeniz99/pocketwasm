using System;
using System.IO;

namespace WasmCore
{
	/// <summary>For a module that has much to do at its start, such as a script engine with the game's own library: the first start does it and saves the state in a file, and the next ones go on from there.</summary>
	/// <remarks>
	/// A file that is cut off, damaged, of another version or of another module is not used: the module starts from its beginning and saves again.
	/// What is in the file is the memory of the module, so whoever changes it changes what the module does, as somebody does who changes the module. It still cannot leave its memory or its limits.
	/// Take only files that this device wrote, and save no secrets. Random numbers that the module drew before stay the same at each start.
	/// </remarks>
	public sealed class SavedStart
	{
		readonly string path;
		readonly int version;

		/// <summary>Whether the last start went on from the file.</summary>
		public bool WasSaved { get; private set; }

		/// <summary>Why the last start could not save the state, such as for a full disk, or null. The module runs all the same.</summary>
		public Exception NotSaved { get; private set; }

		/// <param name="path">A folder that is there and a name, without an ending: the file is path.0 or path.1.</param>
		/// <param name="version">Another number starts from the beginning. Raise it when the functions of C# or anything else that the start uses changes; a changed module needs no other number.</param>
		public SavedStart(string path, int version)
		{
			this.path = path ?? throw new ArgumentNullException(nameof(path));
			this.version = version;
		}

		/// <summary>An instance that has started.</summary>
		/// <param name="store">Makes the store for it. It is called twice when a file turns out to be wrong.</param>
		/// <param name="first">What to do at the first start, after the start function of the module: call its functions, load a library. An exception of it passes to you, and nothing is saved.</param>
		public Instance Start(Module module, Imports imports, Func<Store> store, Action<Instance> first)
		{
			WasSaved = false; NotSaved = null;
			Instance instance;
			for (int place = 0; place < 2; place++)
				try
				{
					byte[] state = TwoPlaces.Read(path, place, out int found);
					if (state == null || found != version) continue;
					instance = Instance.Continue(state, module, imports, store());
					WasSaved = true;
					return instance;
				}
				catch (Exception e) when (e is WasmTrap || e is IOException || e is UnauthorizedAccessException) { }
			instance = new Instance(module, imports, store());
			first(instance);
			try { TwoPlaces.Write(path, version, instance.Save()); }
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException) { NotSaved = e; }
			return instance;
		}
	}
}
