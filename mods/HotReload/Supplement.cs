using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Mono.Cecil;
using Mono.Cecil.Cil;
using FieldAttributes = Mono.Cecil.FieldAttributes;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using MethodBody = Mono.Cecil.Cil.MethodBody;
using TypeAttributes = Mono.Cecil.TypeAttributes;

namespace HotReload;

/// <summary>
/// A small extra assembly beside the running mod. .NET cannot add anything to a loaded class of a mod, so this holds the new classes
/// as they are, and what was added to existing classes: methods and changed methods as static methods whose first parameter is "this",
/// static fields as they are, and other fields in a table by object. Everything else still means the running mod.
/// </summary>
internal sealed class Supplement
{
	private const string Initialize = "~initialize", FirstValues = "~first", Renew = "~renew", FlagSuffix = "~base";
	private static int count;

	private readonly Comparison plan;
	private readonly ModuleDefinition fresh, module;
	private readonly HashSet<string> added; // Full names of new types, with those inside them.
	private readonly Dictionary<string, TypeDefinition> shells = [];
	private readonly Dictionary<string, MethodDefinition> methods = []; // By the full name in the fresh build.
	private readonly Dictionary<string, FieldDefinition> fields = [];
	private readonly Dictionary<string, MethodDefinition> tables = []; // Owner of added object fields -> method that finds them.
	private readonly Dictionary<string, MethodDefinition> first = []; // Owner of added object fields -> method that gives them their first values.
	private readonly Dictionary<string, FieldDefinition> flags = []; // Added override -> "the next call is meant for the parent".
	private readonly Dictionary<MethodDefinition, TypeDefinition> bound = [];
	private Assembly loaded;

	public Supplement(Comparison plan, ModuleDefinition fresh)
	{
		this.plan = plan;
		this.fresh = fresh;
		added = plan.NewTypes.SelectMany(WithNested).Select(t => t.FullName).ToHashSet();
		string name = $"{fresh.Assembly.Name.Name}~{++count}";
		module = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(name, new Version(1, 0)), name, new ModuleParameters { Kind = ModuleKind.Dll, AssemblyResolver = fresh.AssemblyResolver }).MainModule;
		// The compiler adds a reference to the core library of this process otherwise.
		foreach (AssemblyNameReference reference in fresh.AssemblyReferences)
			module.AssemblyReferences.Add(new AssemblyNameReference(reference.Name, reference.Version) { PublicKeyToken = reference.PublicKeyToken, Culture = reference.Culture });
		Build();
	}

	private static IEnumerable<TypeDefinition> WithNested(TypeDefinition type) => type.NestedTypes.SelectMany(WithNested).Prepend(type);

	private void Build()
	{
		IgnoreAccessChecks();

		// First all names, then the contents, because they refer to each other.
		List<(TypeDefinition From, TypeDefinition To)> types = [];
		foreach (TypeDefinition type in plan.NewTypes)
			Declare(type, type.DeclaringType == null ? null : Shell(type.DeclaringType), types);
		foreach ((TypeDefinition from, TypeDefinition to) in types)
			DeclareMembers(from, to);
		foreach (FieldDefinition field in plan.NewFields)
			DeclareField(field);
		List<(MethodDefinition From, MethodDefinition To)> moved = plan.Methods.Concat(plan.NewMethods).Select(m => (m, DeclareStatic(m))).ToList();

		foreach ((TypeDefinition from, TypeDefinition to) in types)
		{
			for (int i = 0; i < from.Methods.Count; i++)
				CopyBody(from.Methods[i], to.Methods[i]);
		}
		foreach ((MethodDefinition from, MethodDefinition to) in moved)
			CopyBody(from, to);
		foreach (MethodDefinition removed in plan.RemovedOverrides)
			CallParent(removed);
		foreach ((MethodDefinition constructor, List<Instruction> instructions) in plan.Initializers)
			CopyInitializer(constructor, instructions);
		foreach ((TypeDefinition type, List<Instruction> instructions) in plan.FirstValues.Where(p => first.ContainsKey(p.Key.FullName)))
			CopyValues(type, first[type.FullName], instructions);
		foreach ((TypeDefinition type, List<Instruction> instructions) in plan.Renewed)
			CopyValues(type, ForObject(type, Renew), instructions);
	}

	private MethodDefinition ForObject(TypeDefinition type, string name)
	{
		TypeDefinition shell = Shell(type);
		MethodDefinition method = new(name, MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
		method.Parameters.Add(new ParameterDefinition("this", 0, Type(type, shell)));
		shell.Methods.Add(method);
		return method;
	}

	private void CopyValues(TypeDefinition type, MethodDefinition to, List<Instruction> instructions)
	{
		CopyBody(type.Methods.First(m => m.IsConstructor && !m.IsStatic && m.Body.Instructions.Contains(instructions[0])), to, instructions);
		to.Body.GetILProcessor().Emit(OpCodes.Ret);
	}

	private void IgnoreAccessChecks()
	{
		TypeDefinition attribute = new("System.Runtime.CompilerServices", "IgnoresAccessChecksToAttribute", TypeAttributes.Class | TypeAttributes.NotPublic, module.ImportReference(CoreType("System", "Attribute")));
		MethodDefinition constructor = new(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
		constructor.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
		constructor.Body.GetILProcessor().Emit(OpCodes.Ret);
		attribute.Methods.Add(constructor);
		module.Types.Add(attribute);
		foreach (string name in module.AssemblyReferences.Select(r => r.Name).Append(fresh.Assembly.Name.Name).ToList())
			module.Assembly.CustomAttributes.Add(new CustomAttribute(constructor) { ConstructorArguments = { new CustomAttributeArgument(module.TypeSystem.String, name) } });
	}

	private TypeReference CoreType(string space, string name, bool value = false) => new(space, name, module, Core(), value);

	private AssemblyNameReference Core() => module.AssemblyReferences.First(r => r.Name == "System.Runtime");

	// The part of an existing class that lives here. It has the same name, so that classes inside it keep theirs.
	private TypeDefinition Shell(TypeDefinition type)
	{
		if (shells.TryGetValue(type.FullName, out TypeDefinition shell))
			return shell;
		shell = new TypeDefinition(type.Namespace, type.Name, TypeAttributes.Class | TypeAttributes.Abstract | TypeAttributes.Sealed | (type.IsNested ? TypeAttributes.NestedPublic : TypeAttributes.Public), module.ImportReference(module.TypeSystem.Object));
		shells[type.FullName] = shell;
		if (type.DeclaringType != null)
			Shell(type.DeclaringType).NestedTypes.Add(shell);
		else
			module.Types.Add(shell);
		return shell;
	}

	private void Declare(TypeDefinition from, TypeDefinition owner, List<(TypeDefinition, TypeDefinition)> all)
	{
		TypeDefinition to = new(from.Namespace, from.Name, from.Attributes) { ClassSize = from.ClassSize, PackingSize = from.PackingSize };
		if (owner == null)
			module.Types.Add(to);
		else
			owner.NestedTypes.Add(to);
		foreach (GenericParameter parameter in from.GenericParameters)
			to.GenericParameters.Add(new GenericParameter(parameter.Name, to) { Attributes = parameter.Attributes });
		all.Add((from, to));
		foreach (TypeDefinition nested in from.NestedTypes)
			Declare(nested, to, all);
	}

	private void DeclareMembers(TypeDefinition from, TypeDefinition to)
	{
		to.BaseType = Type(from.BaseType, to);
		CopyConstraints(from, to);
		foreach (InterfaceImplementation i in from.Interfaces)
			to.Interfaces.Add(new InterfaceImplementation(Type(i.InterfaceType, to)));
		CopyAttributes(from, to);
		foreach (FieldDefinition field in from.Fields)
		{
			FieldDefinition copy = new(field.Name, field.Attributes, Type(field.FieldType, to)) { InitialValue = field.InitialValue };
			if (field.HasConstant)
				copy.Constant = field.Constant;
			if (field.HasLayoutInfo)
				copy.Offset = field.Offset;
			CopyAttributes(field, copy);
			to.Fields.Add(copy);
		}
		foreach (MethodDefinition method in from.Methods)
		{
			MethodDefinition copy = new(method.Name, method.Attributes, module.TypeSystem.Void) { ImplAttributes = method.ImplAttributes };
			to.Methods.Add(copy);
			foreach (GenericParameter parameter in method.GenericParameters)
				copy.GenericParameters.Add(new GenericParameter(parameter.Name, copy) { Attributes = parameter.Attributes });
			CopyConstraints(method, copy);
			copy.ReturnType = Type(method.ReturnType, copy);
			foreach (ParameterDefinition parameter in method.Parameters)
				copy.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, Type(parameter.ParameterType, copy)));
			foreach (MethodReference replaced in method.Overrides)
				copy.Overrides.Add(Method(replaced, copy));
			CopyAttributes(method, copy);
		}
	}

	private void CopyConstraints(IGenericParameterProvider from, IGenericParameterProvider to)
	{
		for (int i = 0; i < from.GenericParameters.Count; i++)
		{
			foreach (GenericParameterConstraint constraint in from.GenericParameters[i].Constraints)
				to.GenericParameters[i].Constraints.Add(new GenericParameterConstraint(Type(constraint.ConstraintType, to)));
		}
	}

	private void CopyAttributes(Mono.Cecil.ICustomAttributeProvider from, Mono.Cecil.ICustomAttributeProvider to)
	{
		foreach (CustomAttribute attribute in from.CustomAttributes)
			to.CustomAttributes.Add(new CustomAttribute(Method(attribute.Constructor, null), attribute.GetBlob()));
	}

	private void DeclareField(FieldDefinition field)
	{
		TypeDefinition shell = Shell(field.DeclaringType);
		if (!field.IsStatic)
			shell = Table(field.DeclaringType, shell);
		FieldDefinition copy = new(field.Name, FieldAttributes.Public | (field.IsStatic ? FieldAttributes.Static : 0), Type(field.FieldType, shell)) { InitialValue = field.InitialValue };
		CopyAttributes(field, copy);
		shell.Fields.Add(copy);
		fields[field.FullName] = copy;
	}

	/// <summary>
	/// class Fields { ... } static ConditionalWeakTable&lt;object, Fields&gt; table;
	/// static Fields Of(object owner) { if (table.TryGetValue(owner, out Fields f)) return f; f = table.GetOrCreateValue(owner); First((Owner)owner); return f; }
	/// </summary>
	private TypeDefinition Table(TypeDefinition owner, TypeDefinition shell)
	{
		if (tables.TryGetValue(owner.FullName, out MethodDefinition known))
			return (TypeDefinition)known.ReturnType;
		TypeDefinition holder = new("", "~fields", TypeAttributes.Class | TypeAttributes.NestedPublic, module.TypeSystem.Object);
		MethodDefinition constructor = new(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
		constructor.Body.GetILProcessor().Emit(OpCodes.Ret);
		holder.Methods.Add(constructor);
		shell.NestedTypes.Add(holder);

		TypeReference open = CoreType("System.Runtime.CompilerServices", "ConditionalWeakTable`2");
		open.GenericParameters.Add(new GenericParameter("TKey", open));
		open.GenericParameters.Add(new GenericParameter("TValue", open));
		GenericInstanceType table = new(open) { GenericArguments = { module.TypeSystem.Object, holder } };
		FieldDefinition field = new("~table", FieldAttributes.Public | FieldAttributes.Static, table);
		shell.Fields.Add(field);
		MethodDefinition start = new(".cctor", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
		ILProcessor il = start.Body.GetILProcessor();
		il.Emit(OpCodes.Newobj, new MethodReference(".ctor", module.TypeSystem.Void, table) { HasThis = true });
		il.Emit(OpCodes.Stsfld, field);
		il.Emit(OpCodes.Ret);
		shell.Methods.Add(start);

		MethodDefinition find = new("~of", MethodAttributes.Public | MethodAttributes.Static, holder) { Parameters = { new ParameterDefinition(module.TypeSystem.Object) } };
		il = find.Body.GetILProcessor();
		KeyValuePair<TypeDefinition, List<Instruction>> values = plan.FirstValues.FirstOrDefault(p => p.Key.FullName == owner.FullName);
		if (values.Key != null)
		{
			find.Body.InitLocals = true;
			find.Body.Variables.Add(new VariableDefinition(holder));
			Instruction make = Instruction.Create(OpCodes.Ldsfld, field);
			il.Emit(OpCodes.Ldsfld, field);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldloca, find.Body.Variables[0]);
			il.Emit(OpCodes.Callvirt, new MethodReference("TryGetValue", module.TypeSystem.Boolean, table) { HasThis = true, Parameters = { new ParameterDefinition(open.GenericParameters[0]), new ParameterDefinition(new ByReferenceType(open.GenericParameters[1])) } });
			il.Emit(OpCodes.Brfalse, make);
			il.Emit(OpCodes.Ldloc_0);
			il.Emit(OpCodes.Ret);
			il.Append(make);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Callvirt, new MethodReference("GetOrCreateValue", open.GenericParameters[1], table) { HasThis = true, Parameters = { new ParameterDefinition(open.GenericParameters[0]) } });
			il.Emit(OpCodes.Stloc_0);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Castclass, Type(owner, shell));
			il.Emit(OpCodes.Call, first[owner.FullName] = ForObject(owner, FirstValues));
			il.Emit(OpCodes.Ldloc_0);
			il.Emit(OpCodes.Ret);
			shell.Methods.Add(find);
			tables[owner.FullName] = find;
			return holder;
		}
		il.Emit(OpCodes.Ldsfld, field);
		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Callvirt, new MethodReference("GetOrCreateValue", open.GenericParameters[1], table) { HasThis = true, Parameters = { new ParameterDefinition(open.GenericParameters[0]) } });
		il.Emit(OpCodes.Ret);
		shell.Methods.Add(find);
		tables[owner.FullName] = find;
		return holder;
	}

	private MethodDefinition DeclareStatic(MethodDefinition method)
	{
		TypeDefinition shell = Shell(method.DeclaringType);
		// Unique, because "static F(Owner)" may exist beside "Owner.F()".
		MethodDefinition copy = new($"{method.Name}~{shell.Methods.Count}", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, Type(method.ReturnType, shell));
		if (method.HasThis)
		{
			TypeReference self = Type(method.DeclaringType, shell);
			copy.Parameters.Add(new ParameterDefinition("this", 0, method.DeclaringType.IsValueType ? new ByReferenceType(self) : self));
		}
		foreach (ParameterDefinition parameter in method.Parameters)
			copy.Parameters.Add(new ParameterDefinition(parameter.Name, 0, Type(parameter.ParameterType, shell)));
		shell.Methods.Add(copy);
		methods[method.FullName] = copy;
		if (plan.NewOverrides.Contains(method))
		{
			FieldDefinition flag = new(copy.Name + FlagSuffix, FieldAttributes.Public | FieldAttributes.Static, module.TypeSystem.Boolean);
			flag.CustomAttributes.Add(new CustomAttribute(new MethodReference(".ctor", module.TypeSystem.Void, CoreType("System", "ThreadStaticAttribute")) { HasThis = true }));
			shell.Fields.Add(flag);
			flags[method.FullName] = flag;
		}
		return copy;
	}

	/// <summary>Contents of a method whose new version leaves everything to its parent.</summary>
	private void CallParent(MethodDefinition removed)
	{
		MethodDefinition copy = DeclareStatic(removed);
		ILProcessor il = copy.Body.GetILProcessor();
		foreach (ParameterDefinition parameter in copy.Parameters)
			il.Emit(OpCodes.Ldarg, parameter);
		il.Emit(OpCodes.Call, Method(plan.ParentOf(removed), copy));
		il.Emit(OpCodes.Ret);
	}

	// Only the parts of the static constructor that give the new fields their first values.
	private void CopyInitializer(MethodDefinition constructor, List<Instruction> instructions)
	{
		MethodDefinition copy = new(Initialize, MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
		Shell(constructor.DeclaringType).Methods.Add(copy);
		CopyBody(constructor, copy, instructions);
		copy.Body.GetILProcessor().Emit(OpCodes.Ret);
	}

	private void CopyBody(MethodDefinition from, MethodDefinition to, List<Instruction> only = null)
	{
		if (!from.HasBody)
			return;
		MethodBody body = to.Body;
		body.InitLocals = from.Body.InitLocals;
		foreach (VariableDefinition variable in from.Body.Variables)
			body.Variables.Add(new VariableDefinition(Type(variable.VariableType, to)));

		Dictionary<Instruction, Instruction> first = [];
		List<(Instruction From, Instruction To)> jumps = [];
		flags.TryGetValue(from.FullName, out FieldDefinition flag);
		Instruction prefix = null;
		foreach (Instruction instruction in only ?? [.. from.Body.Instructions])
		{
			int start = body.Instructions.Count;
			foreach (Instruction copy in Translate(instruction, from, to, flag))
				body.Instructions.Add(copy);
			first[instruction] = body.Instructions[start];
			if (instruction.Operand is Instruction or Instruction[])
				jumps.Add((instruction, body.Instructions[^1]));
			// "constrained." must stay directly in front of its call.
			if (prefix != null && body.Instructions.Count > start + 1)
				throw new NotSupportedException("a changed call through a generic parameter in " + from.FullName);
			prefix = instruction.OpCode == OpCodes.Constrained ? instruction : null;
		}
		foreach ((Instruction original, Instruction copy) in jumps)
			copy.Operand = original.Operand is Instruction target ? first[target] : ((Instruction[])original.Operand).Select(t => first[t]).ToArray();
		if (only != null)
			return;
		foreach (ExceptionHandler handler in from.Body.ExceptionHandlers)
		{
			body.ExceptionHandlers.Add(new ExceptionHandler(handler.HandlerType)
			{
				CatchType = handler.CatchType == null ? null : Type(handler.CatchType, to),
				TryStart = At(handler.TryStart), TryEnd = At(handler.TryEnd), HandlerStart = At(handler.HandlerStart), HandlerEnd = At(handler.HandlerEnd), FilterStart = At(handler.FilterStart),
			});
		}

		Instruction At(Instruction original) => original == null ? null : first[original];
	}

	private IEnumerable<Instruction> Translate(Instruction instruction, MethodDefinition from, MethodDefinition to, FieldDefinition flag)
	{
		OpCode code = Long(instruction.OpCode);
		switch (instruction.Operand)
		{
			case null:
				return [Instruction.Create(code)];
			case Instruction or Instruction[]:
				Instruction jump = Instruction.Create(OpCodes.Nop);
				jump.OpCode = code;
				return [jump];
			case VariableDefinition variable:
				return [Instruction.Create(code, to.Body.Variables[variable.Index])];
			case ParameterDefinition parameter:
				return [Instruction.Create(code, from.HasThis && to.HasThis && parameter.Index < 0 ? to.Body.ThisParameter : to.Parameters[parameter.Index + (from.HasThis && !to.HasThis ? 1 : 0)])];
			case TypeReference type:
				return [Instruction.Create(code, Type(type, to))];
			case FieldReference field:
				return Translate(code, field, to);
			case MethodReference method:
				if (methods.TryGetValue(method.FullName, out MethodDefinition moved) && plan.IsNew(method.FullName))
					return code == OpCodes.Callvirt || code == OpCodes.Call ? [Instruction.Create(OpCodes.Call, moved)]
						: code == OpCodes.Ldftn && method.HasThis && IsForGameMethod(instruction, from) ? [Instruction.Create(OpCodes.Newobj, Bound(moved, out MethodDefinition run)), Instruction.Create(code, run)]
						: code == OpCodes.Ldftn ? [Instruction.Create(code, moved)]
						: throw new NotSupportedException(code.Name + " " + method.FullName);
				Instruction call = Instruction.Create(code, Method(method, to));
				return flag != null && code == OpCodes.Call && method.HasThis && method.Name == from.Name && method.FullName != from.FullName
					? [Instruction.Create(OpCodes.Ldc_I4_1), Instruction.Create(OpCodes.Stsfld, flag), call] : [call];
			case Mono.Cecil.CallSite:
				throw new NotSupportedException("function pointers");
			case string text:
				return [Instruction.Create(code, text)];
			case int number:
				return [Instruction.Create(code, number)];
			case long number:
				return [Instruction.Create(code, number)];
			case float number:
				return [Instruction.Create(code, number)];
			case double number:
				return [Instruction.Create(code, number)];
			case sbyte number:
				return [Instruction.Create(code, number)];
			case byte number:
				return [Instruction.Create(code, number)];
			default:
				throw new NotSupportedException(instruction.ToString());
		}
	}

	private static bool IsForGameMethod(Instruction instruction, MethodDefinition from) => instruction.Next is { OpCode.Code: Code.Newobj, Operand: MethodReference { DeclaringType: var type } }
		&& (type.Scope.Name == "TerrariaHooks" || type.FullName.StartsWith("MonoMod.") || type.GetElementType().FullName.StartsWith("MonoMod.")
			|| from.Body.Instructions.Any(i => i.Operand is MethodReference { DeclaringType: var user } && (user.Name == "MonoModHooks" || user.Namespace.StartsWith("MonoMod"))));

	/// <summary>
	/// A changed method of the game refuses a static method with an object. So this makes a class that holds the object:
	/// class Bound(Owner self) { R Run(...) => Moved(self, ...); }
	/// </summary>
	/// <returns>Its constructor.</returns>
	private MethodDefinition Bound(MethodDefinition moved, out MethodDefinition run)
	{
		if (bound.TryGetValue(moved, out TypeDefinition holder))
		{
			run = holder.Methods[1];
			return holder.Methods[0];
		}
		holder = new TypeDefinition("", moved.Name + "~bound", TypeAttributes.Class | TypeAttributes.NestedPublic, module.TypeSystem.Object);
		FieldDefinition self = new("self", FieldAttributes.Public, moved.Parameters[0].ParameterType);
		holder.Fields.Add(self);
		MethodDefinition constructor = new(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void) { Parameters = { new ParameterDefinition(self.FieldType) } };
		ILProcessor il = constructor.Body.GetILProcessor();
		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Ldarg_1);
		il.Emit(OpCodes.Stfld, self);
		il.Emit(OpCodes.Ret);
		run = new MethodDefinition("Run", MethodAttributes.Public | MethodAttributes.HideBySig, moved.ReturnType);
		il = run.Body.GetILProcessor();
		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Ldfld, self);
		foreach (ParameterDefinition parameter in moved.Parameters.Skip(1))
		{
			run.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, parameter.ParameterType));
			il.Emit(OpCodes.Ldarg, run.Parameters[^1]);
		}
		il.Emit(OpCodes.Call, moved);
		il.Emit(OpCodes.Ret);
		holder.Methods.Add(constructor);
		holder.Methods.Add(run);
		moved.DeclaringType.NestedTypes.Add(holder);
		return (bound[moved] = holder).Methods[0];
	}

	private IEnumerable<Instruction> Translate(OpCode code, FieldReference field, MethodDefinition to)
	{
		if (!fields.TryGetValue(field.FullName, out FieldDefinition here))
			return [Instruction.Create(code, Field(field, to))];
		if (here.IsStatic)
			return [Instruction.Create(code, here)];

		Instruction find = Instruction.Create(OpCodes.Call, tables[field.DeclaringType.FullName]);
		if (code != OpCodes.Stfld)
			return [find, Instruction.Create(code, here)];
		VariableDefinition value = new(here.FieldType);
		to.Body.Variables.Add(value);
		return [Instruction.Create(OpCodes.Stloc, value), find, Instruction.Create(OpCodes.Ldloc, value), Instruction.Create(code, here)];
	}

	// Added instructions may move a target out of reach of the short forms.
	private static OpCode Long(OpCode code) => code.OperandType != OperandType.ShortInlineBrTarget ? code
		: (OpCode)typeof(OpCodes).GetField(code.Code.ToString()[..^2]).GetValue(null);

	// --- References. Cecil takes everything from the fresh build for the running mod; what is new is here instead.

	private TypeReference Type(TypeReference type, IGenericParameterProvider context) => type == null ? null : Here(module.ImportReference(type, context));

	private TypeReference Here(TypeReference type)
	{
		switch (type)
		{
			case null or GenericParameter:
				return type;
			case GenericInstanceType generic:
				foreach (TypeReference argument in generic.GenericArguments)
					Here(argument);
				Here(generic.ElementType);
				return type;
			case RequiredModifierType required:
				Here(required.ModifierType);
				Here(required.ElementType);
				return type;
			case OptionalModifierType optional:
				Here(optional.ModifierType);
				Here(optional.ElementType);
				return type;
			case FunctionPointerType:
				throw new NotSupportedException("function pointers");
			case TypeSpecification specification:
				Here(specification.ElementType);
				return type;
		}
		if (type is not TypeDefinition && added.Contains(type.FullName))
		{
			TypeReference outermost = type;
			while (outermost.DeclaringType != null)
				outermost = outermost.DeclaringType;
			if (outermost is not TypeDefinition)
				outermost.Scope = module;
		}
		return type;
	}

	private FieldReference Field(FieldReference field, IGenericParameterProvider context)
	{
		FieldReference result = module.ImportReference(field, context);
		Here(result.DeclaringType);
		Here(result.FieldType);
		return result;
	}

	private MethodReference Method(MethodReference method, IGenericParameterProvider context)
	{
		MethodReference result = context == null ? module.ImportReference(method) : module.ImportReference(method, context);
		if (result is GenericInstanceMethod generic)
		{
			foreach (TypeReference argument in generic.GenericArguments)
				Here(argument);
		}
		MethodReference element = result.GetElementMethod();
		Here(element.DeclaringType);
		Here(element.ReturnType);
		foreach (ParameterDefinition parameter in element.Parameters)
			Here(parameter.ParameterType);
		return result;
	}

	// --- After building.

	public void Load(Assembly running)
	{
		using MemoryStream stream = new();
		module.Write(stream);
		stream.Position = 0;
		loaded = AssemblyLoadContext.GetLoadContext(running).LoadFromStream(stream);
		foreach (string type in plan.Initializers.Select(i => i.Constructor.DeclaringType.FullName))
			RuntimeHelpers.RunClassConstructor(Loaded(type).TypeHandle);
		foreach (string type in plan.Initializers.Select(i => i.Constructor.DeclaringType.FullName))
			Loaded(type).GetMethod(Initialize).Invoke(null, null);
	}

	private Type Loaded(string type) => loaded.GetType(type.Replace('/', '+'), throwOnError: true);

	public IEnumerable<Type> Content => plan.NewContent.Select(t => Loaded(t.FullName));

	/// <summary>Where a static field lives that this build added or that starts with another value; null for all others.</summary>
	public FieldInfo FindField(string type, string field) => fields.Values.Any(f => f.IsStatic && f.Name == field && f.DeclaringType.FullName == type) ? Loaded(type).GetField(field) : null;

	/// <summary>Gives fields of an existing object their new first values.</summary>
	public void RenewFields(string type, object content) => Loaded(type).GetMethod(Renew).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [content], null);

	/// <summary>The new contents of a method.</summary>
	public MethodInfo Find(MethodDefinition method) => Loaded(method.DeclaringType.FullName).GetMethod(methods[method.FullName].Name);

	/// <summary>True when an added override calls its parent, which must then not call the override again.</summary>
	public FieldInfo FindFlag(MethodDefinition method) => Loaded(method.DeclaringType.FullName).GetField(flags[method.FullName].Name);
}
