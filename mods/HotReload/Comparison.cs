using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HotReload;

/// <summary>Which methods differ between the running build of a mod and a new one, and can they be replaced in the running game?</summary>
internal sealed class Comparison
{
	// These have already run, so a new version of them would change nothing until the mods are loaded again.
	private static readonly HashSet<string> LoadingMethods = [
		".cctor", "Load", "IsLoadingEnabled", "SetStaticDefaults", "AutoStaticDefaults", "SetupContent", "PostSetupContent", "OnModLoad", "Register",
		"AddRecipes", "AddRecipeGroups", "PostAddRecipes", "PostSetupRecipes", "ModifyTypeSets", "ResizeArrays",
	];

	// The runtime copies methods up to about this size into the methods that call them.
	private const int LargestInlined = 100;

	/// <summary>Why the mods must be loaded again, or null.</summary>
	public string ReloadReason { get; private set; }

	/// <summary>New versions of the methods to replace.</summary>
	public List<MethodDefinition> Methods { get; } = [];
	public int Changed { get; private set; }

	public Comparison(ModuleDefinition running, ModuleDefinition fresh)
	{
		string difference = Shape(running).Except(Shape(fresh)).Concat(Shape(fresh).Except(Shape(running))).FirstOrDefault();
		if (difference != null)
		{
			ReloadReason = difference;
			return;
		}

		Dictionary<string, MethodDefinition> before = AllMethods(running).ToDictionary(m => m.FullName), after = AllMethods(fresh).ToDictionary(m => m.FullName);
		HashSet<string> changed = after.Keys.Where(name => Text(before[name]) != Text(after[name])).ToHashSet();
		Changed = changed.Count;

		ReloadReason = changed.FirstOrDefault(name => after[name].HasGenericParameters || after[name].DeclaringType.HasGenericParameters)
			?? WithCallees(after, after.Values.Where(RunsWhileLoading).Select(m => m.FullName)).FirstOrDefault(changed.Contains);
		if (ReloadReason == null)
			Methods.AddRange(WithInliningCallers(after, changed).Select(name => after[name]));
	}

	private static bool RunsWhileLoading(MethodDefinition method) =>
		LoadingMethods.Contains(method.Name) || method.IsConstructor && IsContent(method.DeclaringType);

	// tModLoader makes one object of each of these while loading.
	private static bool IsContent(TypeDefinition type)
	{
		for (TypeReference parent = type.BaseType; parent != null; parent = (parent as TypeDefinition)?.BaseType)
		{
			if (parent.Namespace == "Terraria.ModLoader" || parent.Namespace == "Terraria.ModLoader.Config")
				return true;
		}
		return type.Interfaces.Any(i => i.InterfaceType.Name == "ILoadable");
	}

	private static IEnumerable<MethodDefinition> AllMethods(ModuleDefinition module) => module.GetTypes().SelectMany(type => type.Methods);

	private static IEnumerable<string> Calls(MethodDefinition method) => !method.HasBody ? [] :
		method.Body.Instructions.Where(i => i.OpCode.FlowControl == FlowControl.Call).Select(i => i.Operand).OfType<MethodReference>().Select(m => m.GetElementMethod().FullName);

	private static HashSet<string> WithCallees(Dictionary<string, MethodDefinition> methods, IEnumerable<string> start)
	{
		HashSet<string> found = start.ToHashSet();
		Queue<string> open = new(found);
		while (open.TryDequeue(out string name))
		{
			foreach (string callee in Calls(methods[name]).Where(methods.ContainsKey).Where(found.Add))
				open.Enqueue(callee);
		}
		return found;
	}

	private static List<string> WithInliningCallers(Dictionary<string, MethodDefinition> methods, HashSet<string> changed)
	{
		ILookup<string, string> callers = methods.Values.SelectMany(m => Calls(m).Distinct().Select(callee => (callee, m.FullName))).ToLookup(p => p.callee, p => p.FullName);
		HashSet<string> found = [.. changed];
		List<string> result = [.. changed];
		for (int i = 0; i < result.Count; i++)
		{
			if (!methods[result[i]].HasBody || methods[result[i]].Body.CodeSize > LargestInlined)
				continue;
			result.AddRange(callers[result[i]].Where(c => !methods[c].HasGenericParameters && !methods[c].DeclaringType.HasGenericParameters && methods[c].Name != ".cctor").Where(found.Add));
		}
		return result;
	}

	/// <summary>Everything except the contents of methods.</summary>
	private static HashSet<string> Shape(ModuleDefinition module)
	{
		HashSet<string> shape = [];
		foreach (TypeDefinition type in module.GetTypes())
		{
			shape.Add($"{type.FullName} : {type.BaseType?.FullName} {string.Join(",", type.Interfaces.Select(i => i.InterfaceType.FullName))} {type.Attributes & ~TypeAttributes.BeforeFieldInit} {Marks(type)}");
			foreach (FieldDefinition field in type.Fields)
				shape.Add($"{field.FullName} {field.Attributes} {Marks(field)}");
			foreach (PropertyDefinition property in type.Properties)
				shape.Add($"{property.FullName} {Marks(property)}");
			foreach (MethodDefinition method in type.Methods)
				shape.Add($"{method.FullName} {method.Attributes} {Marks(method)}");
		}
		return shape;
	}

	// The compiler's own marks for lambdas and iterators only repeat what the members already say.
	private static string Marks(ICustomAttributeProvider member) =>
		string.Join(",", member.CustomAttributes.Where(a => !a.AttributeType.Namespace.StartsWith("System.")).Select(a => a.AttributeType.Name + Convert.ToHexString(a.GetBlob())));

	private static string Text(MethodDefinition method)
	{
		if (!method.HasBody)
			return "";
		StringBuilder text = new();
		foreach (VariableDefinition variable in method.Body.Variables)
			text.Append(variable.VariableType.FullName).Append(variable.IsPinned).Append('\n');
		Dictionary<Instruction, int> numbers = method.Body.Instructions.Select((instruction, i) => (instruction, i)).ToDictionary(p => p.instruction, p => p.i);
		int Number(Instruction target) => target == null ? -1 : numbers[target];
		foreach (Instruction instruction in method.Body.Instructions)
		{
			string operand = instruction.Operand switch
			{
				Instruction target => Number(target).ToString(),
				Instruction[] targets => string.Join(",", targets.Select(Number)),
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
		foreach (ExceptionHandler handler in method.Body.ExceptionHandlers)
			text.Append($"{handler.HandlerType} {handler.CatchType?.FullName} {Number(handler.TryStart)} {Number(handler.TryEnd)} {Number(handler.HandlerStart)} {Number(handler.HandlerEnd)} {Number(handler.FilterStart)}\n");
		return text.ToString();
	}
}
