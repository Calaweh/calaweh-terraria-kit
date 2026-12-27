using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HotReload;

/// <summary>What is new in a build of a mod, and can the running game take it over?</summary>
internal sealed class Comparison
{
	// These have already run, so a new version of them would change nothing until the mods are loaded again.
	private static readonly HashSet<string> LoadingMethods = [
		"Load", "IsLoadingEnabled", "AutoStaticDefaults", "SetupContent", "PostSetupContent", "OnModLoad", "Register", "ModifyTypeSets", "ResizeArrays",
	];
	private static readonly HashSet<string> RecipeMethods = ["AddRecipes", "AddRecipeGroups", "PostAddRecipes", "PostSetupRecipes"];
	private const string StaticDefaults = "SetStaticDefaults", StaticConstructor = ".cctor";

	// Classes of which new ones can join while the game runs, see Slots and Others.
	private static readonly HashSet<string> Joining = [.. new[] { "NPC", "Item", "Projectile", "Tile", "Wall", "Buff", "Dust", "System", "Player", "Command" }.Select(n => "Terraria.ModLoader.Mod" + n)];
	private static readonly HashSet<string> LoadingOnly = ["AddBossHeadTexture", "AddNPCHeadTexture", "AddEquipTexture", "AddContent", "RegisterKeybind", "AddMusicBox"];

	// tModLoader calls these directly. For some others it notes at its start which of them override something; Others corrects these notes.
	private static readonly HashSet<string> AskedDirectly = [
		"System.Object", "Terraria.ModLoader.ModNPC", "Terraria.ModLoader.ModItem", "Terraria.ModLoader.ModProjectile", "Terraria.ModLoader.ModTile", "Terraria.ModLoader.ModWall",
		"Terraria.ModLoader.ModBuff", "Terraria.ModLoader.ModDust", "Terraria.ModLoader.ModType", "Terraria.ModLoader.ModTexturedType",
		"Terraria.ModLoader.ModSystem", "Terraria.ModLoader.ModPlayer",
	];
	private static readonly HashSet<string> Global = ["Terraria.ModLoader.GlobalNPC", "Terraria.ModLoader.GlobalItem", "Terraria.ModLoader.GlobalProjectile"];
	private static readonly HashSet<string> NotedElsewhere = ["SetDefaults", "AppliesToEntity", "NewInstance", "Clone", "get_InstancePerEntity", "get_CloneNewInstances"];

	// The runtime copies methods up to about this size into the methods that call them.
	private const int LargestInlined = 100;

	/// <summary>Why the mods must be loaded again, or null.</summary>
	public string ReloadReason { get; private set; }

	/// <summary>Existing methods that get new contents.</summary>
	public List<MethodDefinition> Methods { get; } = [];

	/// <summary>Added to existing classes.</summary>
	public List<MethodDefinition> NewMethods { get; } = [];
	public HashSet<MethodDefinition> NewOverrides { get; } = [];

	/// <summary>From the running build: the parent's version is to run instead.</summary>
	public List<MethodDefinition> RemovedOverrides { get; } = [];

	/// <summary>With all classes inside them.</summary>
	public List<TypeDefinition> NewTypes { get; } = [];

	/// <summary>Added to existing classes. Also static fields that start with another value than before: they are replaced by new ones.</summary>
	public List<FieldDefinition> NewFields { get; } = [];
	public List<(MethodDefinition Constructor, List<Instruction> Instructions)> Initializers { get; } = [];

	/// <summary>Those of the new classes that tModLoader has to know.</summary>
	public List<TypeDefinition> NewContent { get; } = [];

	/// <summary>Recipes have to be made again.</summary>
	public bool Recipes { get; private set; }

	/// <summary>Classes whose SetStaticDefaults has to run again.</summary>
	public List<string> StaticDefaultsOf { get; } = [];

	public int Changed { get; private set; }
	public int Added => NewMethods.Count + NewTypes.Count + NewFields.Count;
	public bool Nothing => Methods.Count + RemovedOverrides.Count + Added == 0;

	private readonly Dictionary<string, MethodDefinition> before, after;
	private readonly HashSet<string> newMethods = [];

	/// <summary>The method in the running build.</summary>
	public MethodDefinition Running(MethodDefinition method) => before[method.FullName];
	public bool IsNew(string method) => newMethods.Contains(method);

	public Comparison(ModuleDefinition running, ModuleDefinition fresh)
	{
		before = AllMethods(running).ToDictionary(m => m.FullName);
		after = AllMethods(fresh).ToDictionary(m => m.FullName);
		ReloadReason = CompareTypes(running, fresh);
		if (ReloadReason != null)
			return;

		HashSet<string> changed = after.Keys.Where(name => before.ContainsKey(name) && !name.Contains("::" + StaticConstructor) && Text(before[name]) != Text(after[name])).ToHashSet();
		Changed = changed.Count;
		HashSet<string> renewed = [];
		ReloadReason = CompareStaticFields(renewed)
			?? changed.FirstOrDefault(name => IsGeneric(after[name]))
			?? WithCallees(after.Values.Where(m => RunsWhileLoading(m) && !added.Contains(m.DeclaringType.FullName)).Select(m => m.FullName), whileLoading: true).FirstOrDefault(name => changed.Contains(name) || newMethods.Contains(name))
			?? NewContent.FirstOrDefault(NeedsLoading)?.FullName;
		if (ReloadReason != null)
			return;
		Recipes = NewMethods.Concat(RemovedOverrides).Any(m => RecipeMethods.Contains(m.Name))
			|| WithCallees(after.Values.Where(m => RecipeMethods.Contains(m.Name)).Select(m => m.FullName)).Any(name => changed.Contains(name) || newMethods.Contains(name));

		HashSet<string> readers = after.Values.Where(m => before.ContainsKey(m.FullName) && m.Name != StaticConstructor && Fields(m).Any(renewed.Contains)).Select(m => m.FullName).ToHashSet();
		ReloadReason = readers.FirstOrDefault(name => IsGeneric(after[name]));
		HashSet<string> replaced = changed.Union(readers).ToHashSet();
		Methods.AddRange(WithInliningCallers(replaced).Select(name => after[name]));
		foreach (MethodDefinition method in after.Values.Where(m => m.Name == StaticDefaults && m.IsVirtual && !m.IsAbstract && !added.Contains(m.DeclaringType.FullName)))
		{
			if (newMethods.Contains(method.FullName) || WithCallees([method.FullName]).Any(replaced.Contains))
				StaticDefaultsOf.Add(method.DeclaringType.FullName);
		}
	}

	private readonly HashSet<string> added = []; // Names of new types.

	private string CompareTypes(ModuleDefinition running, ModuleDefinition fresh)
	{
		Dictionary<string, TypeDefinition> old = running.GetTypes().ToDictionary(t => t.FullName);
		HashSet<string> left = fresh.GetTypes().Select(t => t.FullName).ToHashSet();
		TypeDefinition gone = old.Values.FirstOrDefault(t => !left.Contains(t.FullName) && IsContent(t));
		if (gone != null)
			return gone.FullName;

		foreach (TypeDefinition type in fresh.GetTypes())
		{
			if (!old.TryGetValue(type.FullName, out TypeDefinition known))
			{
				added.Add(type.FullName);
				if (type.HasGenericParameters && type.IsNested && type.DeclaringType.HasGenericParameters)
					return type.FullName;
				if (IsContent(type) && !type.IsAbstract)
				{
					if (type.IsValueType || !Ancestors(type).Any(t => Joining.Contains(t.FullName)) || Ancestors(type).Prepend(type).Any(t => t.CustomAttributes.Any(a => a.AttributeType.Name is "AutoloadHead" or "AutoloadBossHead" or "AutoloadEquip")))
						return type.FullName;
					NewContent.Add(type);
				}
				if (type.DeclaringType == null || !added.Contains(type.DeclaringType.FullName))
					NewTypes.Add(type);
				continue;
			}
			if (Shape(known) != Shape(type))
				return type.FullName;
			string reason = CompareMembers(known, type);
			if (reason != null)
				return reason;
		}
		return null;
	}

	private string CompareMembers(TypeDefinition old, TypeDefinition type)
	{
		Dictionary<string, FieldDefinition> fields = old.Fields.ToDictionary(f => f.FullName);
		foreach (FieldDefinition field in type.Fields)
		{
			if (fields.TryGetValue(field.FullName, out FieldDefinition known))
			{
				if (known.IsStatic != field.IsStatic || Marks(known) != Marks(field))
					return field.FullName;
			}
			else if (field.IsLiteral)
				continue; // Its value is written wherever it is used.
			else if (type.HasGenericParameters || !field.IsStatic && type.IsValueType || Ancestors(type).Any(t => t.FullName == "Terraria.ModLoader.Config.ModConfig"))
				return field.FullName;
			else
				NewFields.Add(field);
		}
		Dictionary<string, string> properties = old.Properties.ToDictionary(p => p.FullName, Marks);
		PropertyDefinition different = type.Properties.FirstOrDefault(p => properties.TryGetValue(p.FullName, out string marks) && marks != Marks(p));
		if (different != null)
			return different.FullName;

		foreach (MethodDefinition method in type.Methods)
		{
			if (before.TryGetValue(method.FullName, out MethodDefinition known))
			{
				if ((known.Attributes & ~MethodAttributes.MemberAccessMask) != (method.Attributes & ~MethodAttributes.MemberAccessMask) || Marks(known) != Marks(method))
					return method.FullName;
				continue;
			}
			if (method.Name == StaticConstructor)
				continue;
			bool replaces = method.IsVirtual && method.IsReuseSlot;
			if (IsGeneric(method) || method.IsConstructor || method.HasOverrides || !method.HasBody || method.IsVirtual && !replaces || LoadingMethods.Contains(method.Name))
				return method.FullName;
			if (replaces)
			{
				if (!CanJoin(method))
					return method.FullName;
				NewOverrides.Add(method);
			}
			newMethods.Add(method.FullName);
			NewMethods.Add(method);
		}
		HashSet<string> left = type.Methods.Select(m => m.FullName).ToHashSet();
		foreach (MethodDefinition removed in old.Methods.Where(m => !left.Contains(m.FullName) && m.IsVirtual))
		{
			if (!removed.IsReuseSlot || IsGeneric(removed) || LoadingMethods.Contains(removed.Name) || !CanJoin(removed))
				return removed.FullName;
			RemovedOverrides.Add(removed);
		}
		return null;
	}

	// "static X x = ...;" of all classes together form static constructors. Cut into one piece for each field, they can be compared.
	private string CompareStaticFields(HashSet<string> renewed)
	{
		List<(MethodDefinition Constructor, FieldDefinition Field, List<Instruction> Instructions)> pieces = [];
		foreach (MethodDefinition constructor in after.Values.Where(m => m.Name == StaticConstructor && !added.Contains(m.DeclaringType.FullName)))
		{
			before.TryGetValue(constructor.FullName, out MethodDefinition known);
			bool same = known != null && Text(known) == Text(constructor);
			Dictionary<string, List<Instruction>> now = Pieces(constructor), then = known == null ? [] : Pieces(known);
			if (now == null || then == null)
			{
				if (!same)
					return constructor.FullName;
				continue;
			}
			if (constructor.DeclaringType.HasGenericParameters)
			{
				if (!same)
					return constructor.FullName;
				continue;
			}
			foreach ((string name, List<Instruction> piece) in now)
			{
				FieldDefinition field = constructor.DeclaringType.Fields.First(f => f.FullName == name);
				pieces.Add((constructor, field, piece));
				if (!then.TryGetValue(name, out List<Instruction> old) || Text(old) != Text(piece))
					renewed.Add(name);
			}
		}
		// What was made from a field that is new must be made again too.
		while (pieces.FirstOrDefault(p => !renewed.Contains(p.Field.FullName) && Fields(p.Instructions).Any(renewed.Contains)) is { Field: not null } next)
			renewed.Add(next.Field.FullName);
		NewFields.AddRange(pieces.Select(p => p.Field).Where(f => renewed.Contains(f.FullName) && !NewFields.Contains(f)));
		foreach (var type in pieces.Where(p => renewed.Contains(p.Field.FullName)).GroupBy(p => p.Constructor))
			Initializers.Add((type.Key, type.SelectMany(p => p.Instructions).ToList()));
		return null;
	}

	/// <returns>Null when the pieces depend on each other.</returns>
	private static Dictionary<string, List<Instruction>> Pieces(MethodDefinition constructor)
	{
		Dictionary<string, List<Instruction>> pieces = [];
		List<Instruction> piece = [];
		if (constructor.Body.HasExceptionHandlers)
			return null;
		foreach (Instruction instruction in constructor.Body.Instructions)
		{
			piece.Add(instruction);
			if (instruction.OpCode != OpCodes.Stsfld || instruction.Previous.OpCode == OpCodes.Dup || ((FieldReference)instruction.Operand).DeclaringType.FullName != constructor.DeclaringType.FullName)
				continue;
			bool closed = piece.All(i => i.Operand is Instruction target ? piece.Contains(target) : i.Operand is not Instruction[] targets || targets.All(piece.Contains));
			if (!closed || !pieces.TryAdd(((FieldReference)instruction.Operand).FullName, piece))
				return null;
			piece = [];
		}
		return piece.All(i => i.OpCode == OpCodes.Ret || i.OpCode == OpCodes.Nop) ? pieces : null;
	}

	/// <summary>The version that runs when this class does not override the method.</summary>
	public MethodReference ParentOf(MethodDefinition method)
	{
		foreach (TypeDefinition type in Ancestors(method.DeclaringType))
		{
			MethodDefinition found = type.Methods.FirstOrDefault(m => m.IsVirtual && m.Name == method.Name && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(method.Parameters.Select(p => p.ParameterType.FullName)));
			if (found != null)
				return !found.IsAbstract && !type.HasGenericParameters ? found : throw new NotSupportedException("the parent of " + method.FullName);
		}
		throw new MissingMethodException(method.FullName);
	}

	private static IEnumerable<TypeDefinition> Ancestors(TypeDefinition type)
	{
		for (TypeDefinition parent = type.BaseType?.Resolve(); parent != null; parent = parent.BaseType?.Resolve())
			yield return parent;
	}

	private static string FirstOutside(TypeDefinition type) => Ancestors(type).First(t => t.Module != type.Module).FullName;

	private static bool CanJoin(MethodDefinition method)
	{
		string outside = FirstOutside(method.DeclaringType);
		return AskedDirectly.Contains(outside) || Global.Contains(outside) && !NotedElsewhere.Contains(method.Name);
	}

	/// <summary>Does it add heads, armour pictures or keys? tModLoader counts them only once.</summary>
	private bool NeedsLoading(TypeDefinition type) => type.Methods.SelectMany(Calls).Any(name => LoadingOnly.Any(l => name.Contains("::" + l + "(")));

	private static bool IsGeneric(MethodDefinition method) => method.HasGenericParameters || method.DeclaringType.HasGenericParameters;

	private static bool RunsWhileLoading(MethodDefinition method) =>
		LoadingMethods.Contains(method.Name) || method.IsConstructor && !method.IsStatic && IsContent(method.DeclaringType) && !IsMadeOften(method.DeclaringType);

	// Every monster and projectile is made by the constructor. Of other classes there is one object from the start, or copies of it.
	private static bool IsMadeOften(TypeDefinition type) => FirstOutside(type) is "Terraria.ModLoader.ModNPC" or "Terraria.ModLoader.ModProjectile"
		&& !Ancestors(type).Prepend(type).TakeWhile(t => t.Module == type.Module).Any(t => t.Methods.Any(m => m.Name == "get_CloneNewInstances"));

	// tModLoader makes one object of each of these while loading.
	private static bool IsContent(TypeDefinition type) => Ancestors(type).Prepend(type).Any(t => t.FullName == "Terraria.ModLoader.Mod" || t.Interfaces.Any(i => i.InterfaceType.Name == "ILoadable"));

	private static IEnumerable<MethodDefinition> AllMethods(ModuleDefinition module) => module.GetTypes().SelectMany(type => type.Methods);

	private static IEnumerable<string> Calls(MethodDefinition method) => Calls(method, false);

	private static IEnumerable<string> Calls(MethodDefinition method, bool whileLoading) => !method.HasBody ? [] :
		method.Body.Instructions.Where(i => i.OpCode.FlowControl == FlowControl.Call || i.OpCode == OpCodes.Ldftn && !(whileLoading && RunsLater(i))).Select(i => i.Operand).OfType<MethodReference>().Select(m => m.GetElementMethod().FullName);

	// A method that is handed to an event of the game or tModLoader, not to a function such as Select. One that rewrites code runs at once.
	private static bool RunsLater(Instruction instruction) => instruction.Next is { OpCode.Code: Code.Newobj, Operand: MethodReference { DeclaringType: var type } }
		&& !type.Namespace.StartsWith("System") && ((MethodReference)instruction.Operand).Parameters.All(p => p.ParameterType.Name != "ILContext");

	private static IEnumerable<string> Fields(MethodDefinition method) => !method.HasBody ? [] : Fields(method.Body.Instructions);
	private static IEnumerable<string> Fields(IEnumerable<Instruction> instructions) => instructions.Select(i => i.Operand).OfType<FieldReference>().Select(f => f.FullName);

	private HashSet<string> WithCallees(IEnumerable<string> start, bool whileLoading = false)
	{
		HashSet<string> found = start.ToHashSet();
		Queue<string> open = new(found);
		while (open.TryDequeue(out string name))
		{
			foreach (string callee in Calls(after[name], whileLoading).Where(after.ContainsKey).Where(found.Add))
				open.Enqueue(callee);
		}
		return found;
	}

	private List<string> WithInliningCallers(HashSet<string> changed)
	{
		ILookup<string, string> callers = after.Values.SelectMany(m => Calls(m).Distinct().Select(callee => (callee, m.FullName))).ToLookup(p => p.callee, p => p.FullName);
		HashSet<string> found = [.. changed];
		List<string> result = [.. changed];
		for (int i = 0; i < result.Count; i++)
		{
			if (!after[result[i]].HasBody || after[result[i]].Body.CodeSize > LargestInlined)
				continue;
			result.AddRange(callers[result[i]].Where(c => before.ContainsKey(c) && !IsGeneric(after[c]) && after[c].Name != StaticConstructor).Where(found.Add));
		}
		return result;
	}

	private static string Shape(TypeDefinition type) =>
		$"{type.BaseType?.FullName} {string.Join(",", type.Interfaces.Select(i => i.InterfaceType.FullName))} {type.Attributes & ~TypeAttributes.BeforeFieldInit & ~TypeAttributes.VisibilityMask} {Marks(type)}";

	// The compiler's own marks for lambdas and iterators only repeat what the members already say.
	private static string Marks(ICustomAttributeProvider member) =>
		string.Join(",", member.CustomAttributes.Where(a => !a.AttributeType.Namespace.StartsWith("System.")).Select(a => a.AttributeType.Name + Convert.ToHexString(a.GetBlob())));

	private static string Text(MethodDefinition method)
	{
		if (!method.HasBody)
			return "";
		StringBuilder text = new();
		foreach (VariableDefinition variable in method.Body.Variables)
			text.Append(variable.VariableType.FullName).Append('\n');
		text.Append(Text(method.Body.Instructions));
		Dictionary<Instruction, int> numbers = Numbers(method.Body.Instructions);
		int Number(Instruction target) => target == null ? -1 : numbers[target];
		foreach (ExceptionHandler handler in method.Body.ExceptionHandlers)
			text.Append($"{handler.HandlerType} {handler.CatchType?.FullName} {Number(handler.TryStart)} {Number(handler.TryEnd)} {Number(handler.HandlerStart)} {Number(handler.HandlerEnd)} {Number(handler.FilterStart)}\n");
		return text.ToString();
	}

	private static Dictionary<Instruction, int> Numbers(IEnumerable<Instruction> instructions) => instructions.Select((instruction, i) => (instruction, i)).ToDictionary(p => p.instruction, p => p.i);

	private static string Text(IEnumerable<Instruction> instructions)
	{
		StringBuilder text = new();
		Dictionary<Instruction, int> numbers = Numbers(instructions);
		foreach (Instruction instruction in instructions)
		{
			string operand = instruction.Operand switch
			{
				Instruction target => numbers[target].ToString(),
				Instruction[] targets => string.Join(",", targets.Select(t => numbers[t])),
				VariableDefinition variable => "v" + variable.Index,
				ParameterDefinition parameter => "p" + parameter.Index,
				MemberReference member => member.FullName,
				float value => BitConverter.SingleToInt32Bits(value).ToString(),
				double value => BitConverter.DoubleToInt64Bits(value).ToString(),
				object other => other.ToString(),
				null => "",
			};
			text.Append(instruction.OpCode.Name).Append(' ').Append(operand).Append('\n');
		}
		return text.ToString();
	}
}
