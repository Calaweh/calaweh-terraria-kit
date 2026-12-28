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
	// These have already run, so a new version of them would change nothing until the mods are loaded again. Others can run again, see LoadingCode.
	private static readonly HashSet<string> LoadingMethods = ["IsLoadingEnabled", "AutoStaticDefaults", "SetupContent", "Register", "ModifyTypeSets", "ResizeArrays"];
	private static readonly HashSet<string> RecipeMethods = ["AddRecipes", "AddRecipeGroups", "PostAddRecipes", "PostSetupRecipes"];
	private const string StaticDefaults = "SetStaticDefaults", StaticConstructor = ".cctor";

	// Classes of which new ones can join while the game runs, see Slots and Others.
	private static readonly HashSet<string> Joining = [.. new[] { "NPC", "Item", "Projectile", "Tile", "Wall", "Buff", "Dust", "System", "Player", "Command" }.Select(n => "Terraria.ModLoader.Mod" + n)];
	private static readonly HashSet<string> LoadingOnly = ["AddEquipTexture", "AddContent", "AddMusicBox"];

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

	/// <summary>For objects that exist already: first values of added fields, and new first values of fields in classes of which there is one object.</summary>
	public Dictionary<TypeDefinition, List<Instruction>> FirstValues { get; } = [];
	public Dictionary<TypeDefinition, List<Instruction>> Renewed { get; } = [];
	public Dictionary<string, string> ObjectFields { get; } = [];

	/// <summary>How the content of this build and of the first one loads, by class.</summary>
	public Dictionary<string, LoadingCode> Loading { get; private set; } = [];
	public Dictionary<string, LoadingCode> FirstLoading { get; private set; } = [];

	/// <summary>Classes that have to load again.</summary>
	public HashSet<string> LoadAgain { get; } = [];

	/// <summary>Those of the new classes that tModLoader has to know.</summary>
	public List<TypeDefinition> NewContent { get; } = [];

	/// <summary>Recipes have to be made again.</summary>
	public bool Recipes { get; private set; }

	/// <summary>Classes whose SetStaticDefaults has to run again.</summary>
	public List<string> StaticDefaultsOf { get; } = [];

	public int Changed { get; private set; }
	public int Added => NewMethods.Count + NewTypes.Count + NewFields.Count;
	public bool Nothing => Methods.Count + RemovedOverrides.Count + Added + Renewed.Count == 0;

	private readonly Dictionary<string, MethodDefinition> before, after;
	private readonly HashSet<string> newMethods = [];

	/// <summary>The method in the running build.</summary>
	public MethodDefinition Running(MethodDefinition method) => before[method.FullName];
	public bool IsNew(string method) => newMethods.Contains(method);

	/// <param name="former">The last build that was taken over, if there was one.</param>
	public Comparison(ModuleDefinition running, ModuleDefinition fresh, Comparison former)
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
			?? CompareConstructors(changed, former)
			?? CompareLoading(running, fresh, former)
			?? WithCallees(after.Values.Where(m => RunsWhileLoading(m) && !added.Contains(m.DeclaringType.FullName)).Select(m => m.FullName), whileLoading: true).FirstOrDefault(name => changed.Contains(name) && !harmless.Contains(name) || newMethods.Contains(name))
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
					if (type.IsValueType || !CanJoin(type) || Ancestors(type).Prepend(type).Any(t => t.CustomAttributes.Any(a => a.AttributeType.Name is "AutoloadEquip")))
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

	// "X x = ...;" of the objects' fields stands at the start of the constructor, before that of the parent is called.
	private string CompareConstructors(HashSet<string> changed, Comparison former)
	{
		HashSet<string> known = before.Values.SelectMany(m => m.DeclaringType.Fields).Select(f => f.FullName).ToHashSet();
		foreach (MethodDefinition constructor in after.Values.Where(m => m.IsConstructor && !m.IsStatic && !m.DeclaringType.HasGenericParameters && !added.Contains(m.DeclaringType.FullName)))
		{
			TypeDefinition type = constructor.DeclaringType;
			bool different = changed.Contains(constructor.FullName), single = IsContent(type) && !IsMadeOften(type);
			if (!different && !single || FirstValues.ContainsKey(type))
				continue;
			if (Split(constructor) is not var (now, rest) || Split(before[constructor.FullName]) is not var (then, oldRest))
			{
				if (single && different)
					return constructor.FullName;
				continue;
			}
			if (single && Text(rest) != Text(oldRest))
				return constructor.FullName;
			List<Instruction> first = now.Where(p => !known.Contains(p.Key) && !UsesParameters(p.Value)).SelectMany(p => p.Value).ToList();
			if (first.Count > 0)
				FirstValues[type] = first;
			if (!single)
				continue;
			harmless.Add(constructor.FullName);
			foreach ((string field, List<Instruction> piece) in now.Where(p => known.Contains(p.Key)))
			{
				string text = ObjectFields[field] = Text(piece);
				string running = former != null && former.ObjectFields.TryGetValue(field, out string last) ? last : then.TryGetValue(field, out List<Instruction> old) ? Text(old) : "";
				if (text == running)
					continue;
				if (UsesParameters(piece))
					return field;
				if (!Renewed.TryGetValue(type, out List<Instruction> all))
					Renewed[type] = all = [];
				all.AddRange(piece);
			}
		}
		return null;
	}

	private readonly HashSet<string> harmless = []; // Changed constructors of single objects, for which Renewed does everything.

	private static bool UsesParameters(List<Instruction> piece) => piece.Any(i => i.Operand is ParameterDefinition || i.OpCode.Code is Code.Ldarg_1 or Code.Ldarg_2 or Code.Ldarg_3);

	/// <returns>Null when the constructor calls another one of its own class, or is written in an unusual way.</returns>
	private static (Dictionary<string, List<Instruction>> Pieces, List<Instruction> Others)? Split(MethodDefinition constructor)
	{
		Dictionary<string, List<Instruction>> pieces = [];
		List<Instruction> piece = [], all = [.. constructor.Body.Instructions];
		for (int i = 0; i < all.Count; i++)
		{
			if (piece.Count == 0 && all[i].OpCode != OpCodes.Ldarg_0 && all[i].OpCode != OpCodes.Nop)
				return null;
			piece.Add(all[i]);
			if (all[i].OpCode == OpCodes.Call && all[i].Operand is MethodReference { Name: ".ctor", DeclaringType: var parent } && parent.FullName == constructor.DeclaringType.BaseType.FullName && piece.Count(p => p.OpCode != OpCodes.Nop) == 2)
				return (pieces, [.. piece, .. all.Skip(i + 1)]);
			if (all[i].OpCode != OpCodes.Stfld || i + 1 == all.Count || all[i + 1].OpCode != OpCodes.Ldarg_0 || ((FieldReference)all[i].Operand).DeclaringType.FullName != constructor.DeclaringType.FullName)
				continue;
			bool closed = piece.All(p => p.Operand is Instruction target ? piece.Contains(target) : p.Operand is not Instruction[] targets || targets.All(piece.Contains));
			if (!closed || !pieces.TryAdd(((FieldReference)all[i].Operand).FullName, piece))
				return null;
			piece = [];
		}
		return null;
	}

	private string CompareLoading(ModuleDefinition running, ModuleDefinition fresh, Comparison former)
	{
		FirstLoading = former?.FirstLoading ?? Codes(running, before);
		Loading = Codes(fresh, after);
		HashSet<string> elsewhere = NewFields.Select(f => f.FullName).ToHashSet(); // They start empty with every build.
		foreach ((string type, LoadingCode code) in Loading.Where(p => FirstLoading.ContainsKey(p.Key)))
		{
			LoadingCode old = former == null ? FirstLoading[type] : former.Loading[type];
			if (code.Text == old.Text && !code.Loaded.Overlaps(elsewhere))
				continue;
			if ((code.Obstacle ?? old.Obstacle) is { } obstacle)
				return obstacle;
			LoadAgain.Add(type);
		}
		return null;

		static Dictionary<string, LoadingCode> Codes(ModuleDefinition module, Dictionary<string, MethodDefinition> build)
		{
			Dictionary<string, string> firstValues = build.Values.Where(m => m.Name == StaticConstructor).Select(Pieces).Where(p => p != null).SelectMany(p => p).ToDictionary(p => p.Key, p => Text(p.Value));
			return module.GetTypes().Where(t => IsContent(t) && !t.IsAbstract && !t.HasGenericParameters && FirstOutside(t) != "Terraria.ModLoader.Config.ModConfig").ToDictionary(t => t.FullName, t => new LoadingCode(t, build, firstValues));
		}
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

	public static IEnumerable<TypeDefinition> Ancestors(TypeDefinition type)
	{
		for (TypeDefinition parent = type.BaseType?.Resolve(); parent != null; parent = parent.BaseType?.Resolve())
			yield return parent;
	}

	private static string FirstOutside(TypeDefinition type) => Ancestors(type).First(t => t.Module != type.Module).FullName;

	private static bool CanJoin(MethodDefinition method)
	{
		string outside = FirstOutside(method.DeclaringType);
		if (LoadingCode.Repeatable.Contains(method.Name))
			return IsContent(method.DeclaringType);
		if (Ancestors(method.DeclaringType).Any(IsKit))
			return true;
		return AskedDirectly.Contains(outside) || Global.Contains(outside) && !NotedElsewhere.Contains(method.Name);
	}

	private static bool CanJoin(TypeDefinition type) => Ancestors(type).Any(t => Joining.Contains(t.FullName) || IsKit(t));

	private static bool IsKit(TypeDefinition type) => type.Methods.Any(m => m.IsStatic && m.Name == Others.Joined);

	/// <summary>Does it add armour pictures or music boxes? tModLoader counts them only once.</summary>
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

	public static IEnumerable<string> Calls(MethodDefinition method, bool whileLoading) => !method.HasBody ? [] :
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

	public static string Text(MethodDefinition method)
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
