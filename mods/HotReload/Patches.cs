using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.Core.Platforms;
using MonoMod.RuntimeDetour;

namespace HotReload;

/// <summary>Leads the methods of a running mod to their new contents. Objects, fields and settings stay as they are.</summary>
internal sealed class Patches(Assembly running)
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

	private List<(Action Apply, Action Undo, IDisposable Hook)> hooks = [];

	/// <summary>Added overrides: the class that gets them and the inherited method.</summary>
	public List<(Type Owner, MethodInfo Method)> Overrides { get; private set; } = [];

	private List<(Action Apply, Action Undo, IDisposable Hook)> formerHooks = [];
	private List<(Type, MethodInfo)> formerOverrides = [];

	/// <summary>Replaces everything that an earlier call has done. <see cref="Keep"/> or <see cref="Revert"/> must follow.</summary>
	/// <param name="supplement">Null when everything is to be as it was at first.</param>
	public void Apply(Comparison plan, Supplement supplement)
	{
		formerHooks = hooks;
		formerOverrides = Overrides;
		if (supplement == null)
		{
			formerHooks.ForEach(h => h.Undo());
			(hooks, Overrides) = ([], []);
			return;
		}
		List<(Action, Action, IDisposable)> added = [];
		List<(Type, MethodInfo)> overrides = [];
		try
		{
			foreach (MethodDefinition method in plan.Methods.Where(m => m.HasBody))
				Lead(Running(plan.Running(method)), supplement.Find(method));
			foreach (MethodDefinition removed in plan.RemovedOverrides)
				Lead(Running(removed), supplement.Find(removed));
			foreach (MethodDefinition method in plan.NewOverrides)
				Insert(method, supplement);
			// All new contents are complete at this point, except for errors found by the runtime.
			hooks.ForEach(h => h.Undo());
			foreach ((Action apply, _, _) in added)
				apply();
		}
		catch
		{
			added.ForEach(a => a.Item3.Dispose());
			hooks = [];
			Revert();
			throw;
		}
		hooks = added;
		Overrides = overrides;

		void Lead(MethodBase old, MethodInfo fresh)
		{
			PlatformTriple.Current.TryDisableInlining(old);
			Hook hook = new(old, fresh, applyByDefault: false);
			added.Add((hook.Apply, hook.Undo, hook));
		}

		// The class itself cannot get another method, so the one that it inherits asks first whether the object is of this class.
		void Insert(MethodDefinition method, Supplement from)
		{
			MethodInfo fresh = from.Find(method);
			FieldInfo flag = from.FindFlag(method);
			Type owner = running.GetType(method.DeclaringType.FullName.Replace('/', '+'), throwOnError: true);
			Type[] parameters = fresh.GetParameters().Skip(1).Select(p => p.ParameterType).ToArray();
			MethodInfo inherited = null;
			for (Type type = owner.BaseType; inherited == null; type = type.BaseType)
				inherited = (type ?? throw new MissingMethodException(method.FullName)).GetMethod(method.Name, All, parameters);
			overrides.Add((owner, inherited));
			PlatformTriple.Current.TryDisableInlining(inherited);
			ILHook hook = new(inherited, il =>
			{
				ILCursor c = new(il);
				ILLabel ask = c.DefineLabel(), original = c.DefineLabel();
				c.EmitLdsfld(flag).EmitBrfalse(ask);
				c.EmitLdcI4(0).EmitStsfld(flag).EmitBr(original);
				c.MarkLabel(ask);
				c.EmitLdarg0().EmitIsinst(owner).EmitBrfalse(original);
				c.EmitLdarg0().EmitCastclass(owner);
				for (int i = 0; i < parameters.Length; i++)
					c.EmitLdarg(i + 1);
				c.EmitCall(fresh).EmitRet();
				c.MarkLabel(original);
			}, applyByDefault: false);
			added.Add((hook.Apply, hook.Undo, hook));
		}
	}

	private MethodBase Running(MethodDefinition method) => running.ManifestModule.ResolveMethod(method.MetadataToken.ToInt32());

	public void Keep()
	{
		formerHooks.ForEach(h => h.Hook.Dispose());
		formerHooks = [];
	}

	/// <summary>Back to what was there before the last <see cref="Apply"/>.</summary>
	public void Revert()
	{
		hooks.ForEach(h => h.Hook.Dispose());
		(hooks, Overrides, formerHooks) = (formerHooks, formerOverrides, []);
		hooks.ForEach(h => h.Apply());
	}

	public void Remove()
	{
		hooks.ForEach(h => h.Hook.Dispose());
		hooks = [];
		Overrides = [];
	}
}
