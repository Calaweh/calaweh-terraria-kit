using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Terraria.ModLoader;

namespace HotReload;

/// <summary>Finds the classes that a mod inherits from: in the game, in .NET and in other mods.</summary>
internal sealed class Libraries : IAssemblyResolver
{
	private readonly Dictionary<string, AssemblyDefinition> known = [];

	public AssemblyDefinition Resolve(AssemblyNameReference name)
	{
		if (known.TryGetValue(name.Name, out AssemblyDefinition library))
			return library;
		Mod mod = ModLoader.Mods.FirstOrDefault(m => m.Name == name.Name);
		ReaderParameters parameters = new() { AssemblyResolver = this };
		if (mod != null && ModFile.Of(mod) is { } file)
		{
			using (file.Open())
				library = AssemblyDefinition.ReadAssembly(new MemoryStream(file.GetBytes(mod.Name + ".dll")), parameters);
		}
		else
			library = AssemblyDefinition.ReadAssembly(Assembly.Load(name.FullName).Location, parameters);
		return known[name.Name] = library;
	}

	public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters) => Resolve(name);

	public void Dispose()
	{
		foreach (AssemblyDefinition library in known.Values)
			library.Dispose();
		known.Clear();
	}
}
