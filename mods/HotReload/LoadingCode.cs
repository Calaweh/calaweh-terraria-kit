using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HotReload;

/// <summary>What the loading methods of one class do in one build. Decides whether they have to run again, and what must be undone first.</summary>
internal sealed class LoadingCode
{
	/// <summary>tModLoader calls these once at the start, in this order. They can run again after <see cref="Undoing"/>.</summary>
	public static readonly string[] Repeatable = ["Load", "OnModLoad", "PostSetupContent"];
	private static readonly HashSet<string> Undoing = ["Unload", "OnModUnload"];
	private static readonly HashSet<string> Filling = ["Add", "TryAdd", "AddRange", "Insert", "set_Item", "Enqueue", "Push", "UnionWith"];

	// tModLoader counts these only while it starts.
	private static readonly HashSet<string> OnlyOnce = ["AddEquipTexture", "AddContent", "AddMusicBox", "AddMusic", "AddGore", "AddBackgroundTexture"];

	/// <summary>The same for two builds when running it again would change nothing.</summary>
	public string Text { get; }

	/// <summary>Methods that are handed to events, by their number in the build.</summary>
	public HashSet<int> Handlers { get; }

	/// <summary>Why this may not run again, or null.</summary>
	public string Obstacle { get; }

	/// <summary>Fields that Unload uses, and those that Load gives a value or fills.</summary>
	public List<FieldReference> Unloaded { get; }
	public HashSet<string> Loaded { get; }

	public LoadingCode(TypeDefinition type, IReadOnlyDictionary<string, MethodDefinition> build, IReadOnlyDictionary<string, string> firstValues)
	{
		List<MethodDefinition> own = Comparison.Ancestors(type).Prepend(type).TakeWhile(t => t.Module == type.Module).SelectMany(t => t.Methods).ToList();
		List<MethodDefinition> loading = Reached(own.Where(m => Repeatable.Contains(m.Name))), unloading = Reached(own.Where(m => Undoing.Contains(m.Name)));
		List<Instruction> code = loading.SelectMany(Instructions).ToList(), undoing = unloading.SelectMany(Instructions).ToList();

		Text = string.Join("\n", loading.Select(m => m.FullName + "\n" + Comparison.Text(m))
			.Concat(code.Select(i => i.Operand).OfType<FieldReference>().Select(f => firstValues.GetValueOrDefault(f.FullName, "")).Distinct()));
		Handlers = code.Where(i => i.OpCode == OpCodes.Ldftn).Select(i => ((MethodReference)i.Operand).GetElementMethod().FullName).Where(build.ContainsKey).Select(name => build[name].MetadataToken.ToInt32()).ToHashSet();
		Loaded = code.Where(i => i.OpCode == OpCodes.Stsfld || i.OpCode == OpCodes.Stfld).Select(i => ((FieldReference)i.Operand).FullName).ToHashSet();
		HashSet<string> filled = code.Select(i => i.Operand).OfType<MethodReference>().Where(m => Filling.Contains(m.Name)).Select(m => m.DeclaringType.FullName).ToHashSet();
		Loaded.UnionWith(code.Select(i => i.Operand).OfType<FieldReference>().Where(f => filled.Contains(f.FieldType.FullName)).Select(f => f.FullName));
		Unloaded = undoing.Select(i => i.Operand).OfType<FieldReference>().Where(f => f.DeclaringType is TypeDefinition { HasGenericParameters: false }).DistinctBy(f => f.FullName).ToList();

		List<MethodReference> calls = code.Select(i => i.Operand).OfType<MethodReference>().ToList();
		HashSet<string> left = undoing.Select(i => i.Operand).OfType<MethodReference>().Where(m => m.Name.StartsWith("remove_")).Select(m => m.DeclaringType.FullName + m.Name["remove_".Length..]).ToHashSet();
		// Changes of the game's own methods are found and undone in any case. Nobody keeps a list of the other events.
		MethodReference obstacle = calls.FirstOrDefault(m => OnlyOnce.Contains(m.Name) || m.Name == "RunOnMainThread" // It would wait for itself.
			|| m.Name.StartsWith("add_") && m.DeclaringType.Scope.Name != "TerrariaHooks" && !left.Contains(m.DeclaringType.FullName + m.Name["add_".Length..]));
		Obstacle = obstacle == null ? null : obstacle.Name.StartsWith("add_") ? $"{type.FullName} does not leave the event {obstacle.Name["add_".Length..]} in Unload" : $"{type.FullName} uses {obstacle.Name}";

		List<MethodDefinition> Reached(IEnumerable<MethodDefinition> start)
		{
			List<MethodDefinition> found = start.ToList();
			HashSet<string> names = found.Select(m => m.FullName).ToHashSet();
			for (int i = 0; i < found.Count; i++)
				found.AddRange(Comparison.Calls(found[i], whileLoading: true).Where(name => build.ContainsKey(name) && names.Add(name)).Select(name => build[name]));
			return found;
		}
	}

	private static IEnumerable<Instruction> Instructions(MethodDefinition method) => method.HasBody ? method.Body.Instructions : [];
}
