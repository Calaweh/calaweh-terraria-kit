using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.Core.Platforms;
using MonoMod.RuntimeDetour;
using MonoMod.Utils;

namespace HotReload;

/// <summary>Runs the contents of new methods in place of those of a running mod. Objects, fields and settings stay as they are.</summary>
internal sealed class Patches(Assembly running)
{
	private readonly Resolver resolver = new(running);
	private List<ILHook> hooks = [];

	/// <summary>Replaces these methods. Methods replaced earlier that are not in the list get their first contents back.</summary>
	public void Apply(IReadOnlyList<MethodDefinition> methods)
	{
		List<(MethodBase Old, MethodDefinition New)> pairs = methods.Where(m => m.HasBody).Select(m => (resolver.Method(m), m)).ToList();
		foreach ((MethodBase old, _) in pairs)
			PlatformTriple.Current.TryDisableInlining(old);

		List<ILHook> added = [];
		try
		{
			foreach ((MethodBase old, MethodDefinition fresh) in pairs)
				added.Add(new ILHook(old, il => Replace(il, fresh), applyByDefault: false));
			Remove(); // All new contents are complete at this point, except for errors found by the runtime.
			foreach (ILHook hook in added)
				hook.Apply();
		}
		catch
		{
			added.ForEach(hook => hook.Dispose());
			throw;
		}
		hooks = added;
	}

	public void Remove()
	{
		hooks.ForEach(hook => hook.Dispose());
		hooks = [];
	}

	private void Replace(ILContext il, MethodDefinition fresh)
	{
		Mono.Cecil.Cil.MethodBody body = il.Body;
		body.Instructions.Clear();
		body.Variables.Clear();
		body.ExceptionHandlers.Clear();
		body.InitLocals = fresh.Body.InitLocals;
		foreach (VariableDefinition variable in fresh.Body.Variables)
		{
			TypeReference type = il.Import(resolver.Type(variable.VariableType));
			body.Variables.Add(new VariableDefinition(variable.IsPinned ? new PinnedType(type) : type));
		}

		Dictionary<Instruction, Instruction> copies = [];
		foreach (Instruction instruction in fresh.Body.Instructions)
		{
			Instruction copy = Instruction.Create(OpCodes.Nop);
			copy.OpCode = instruction.OpCode;
			copies[instruction] = copy;
			body.Instructions.Add(copy);
		}
		foreach ((Instruction instruction, Instruction copy) in copies)
		{
			copy.Operand = instruction.Operand switch
			{
				Instruction target => copies[target],
				Instruction[] targets => targets.Select(t => copies[t]).ToArray(),
				VariableDefinition variable => body.Variables[variable.Index],
				// The runtime version of an instance method has `this` as an ordinary first parameter.
				ParameterDefinition parameter => il.Method.Parameters[parameter.Index + (fresh.HasThis && !il.Method.HasThis ? 1 : 0)],
				TypeReference type => Checked(il.Import(resolver.Type(type)), resolver.Type(type)),
				FieldReference field => Checked(il.Import(resolver.Field(field)), resolver.Field(field)),
				MethodReference method => Checked(il.Import(resolver.Method(method)), resolver.Method(method)),
				CallSite => throw new NotSupportedException("function pointers"),
				_ => instruction.Operand,
			};
		}
		foreach (ExceptionHandler handler in fresh.Body.ExceptionHandlers)
		{
			body.ExceptionHandlers.Add(new ExceptionHandler(handler.HandlerType)
			{
				CatchType = handler.CatchType == null ? null : il.Import(resolver.Type(handler.CatchType)),
				TryStart = At(handler.TryStart), TryEnd = At(handler.TryEnd), HandlerStart = At(handler.HandlerStart), HandlerEnd = At(handler.HandlerEnd), FilterStart = At(handler.FilterStart),
			});
		}

		Instruction At(Instruction original) => original == null ? null : copies[original];
	}

	// MonoMod looks members up by name again. After the mods were loaded twice it could find those of the old copy.
	private static T Checked<T>(T imported, MemberInfo wanted) where T : MemberReference
	{
		MemberInfo found = imported switch
		{
			TypeReference type => type.ResolveReflection(),
			FieldReference field => field.ResolveReflection(),
			MethodReference method => method.ResolveReflection(),
			_ => null,
		};
		if (found?.Module != wanted.Module)
			throw new InvalidOperationException($"{wanted} was found in another copy of the mod");
		return imported;
	}
}
