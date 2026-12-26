using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Mono.Cecil;

namespace HotReload;

/// <summary>Finds what the new build mentions in the running game. The mod's own members are taken from the running mod.</summary>
internal sealed class Resolver(Assembly running)
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

	private readonly AssemblyLoadContext context = AssemblyLoadContext.GetLoadContext(running);

	public Type Type(TypeReference reference, Type[] typeArguments = null, Type[] methodArguments = null)
	{
		switch (reference)
		{
			case GenericParameter parameter:
				return (parameter.Type == GenericParameterType.Type ? typeArguments : methodArguments)[parameter.Position];
			case Mono.Cecil.ByReferenceType byReference:
				return Type(byReference.ElementType, typeArguments, methodArguments).MakeByRefType();
			case Mono.Cecil.PointerType pointer:
				return Type(pointer.ElementType, typeArguments, methodArguments).MakePointerType();
			case Mono.Cecil.ArrayType array:
				Type element = Type(array.ElementType, typeArguments, methodArguments);
				return array.IsVector ? element.MakeArrayType() : element.MakeArrayType(array.Rank);
			case GenericInstanceType generic:
				return Type(generic.ElementType).MakeGenericType(generic.GenericArguments.Select(a => Type(a, typeArguments, methodArguments)).ToArray());
			case IModifierType modified:
				return Type(modified.ElementType, typeArguments, methodArguments);
			case PinnedType pinned:
				return Type(pinned.ElementType, typeArguments, methodArguments);
		}
		Assembly assembly = reference.Scope is AssemblyNameReference name ? context.LoadFromAssemblyName(new AssemblyName(name.FullName)) : running;
		return assembly.GetType(reference.FullName.Replace('/', '+'), throwOnError: true);
	}

	public FieldInfo Field(FieldReference reference)
	{
		Type owner = Type(reference.DeclaringType);
		return owner.GetField(reference.Name, All) ?? throw new MissingFieldException(reference.FullName);
	}

	public MethodBase Method(MethodReference reference)
	{
		Type owner = Type(reference.DeclaringType);
		MethodReference definition = reference.GetElementMethod();
		if (owner.IsArray) // Several dimensions: the runtime makes these methods itself.
			return owner.GetMembers(All | BindingFlags.FlattenHierarchy).OfType<MethodBase>().First(m => m.Name == reference.Name && m.GetParameters().Length == reference.Parameters.Count);

		Type open = owner.IsGenericType ? owner.GetGenericTypeDefinition() : owner;
		Type[] typeArguments = open.GetGenericArguments();
		MethodBase found = open.GetMembers(All).OfType<MethodBase>().FirstOrDefault(Matches) ?? throw new MissingMethodException(reference.FullName);
		if (owner.IsGenericType)
			found = MethodBase.GetMethodFromHandle(found.MethodHandle, owner.TypeHandle);
		return reference is GenericInstanceMethod generic ? ((MethodInfo)found).MakeGenericMethod(generic.GenericArguments.Select(a => Type(a)).ToArray()) : found;

		bool Matches(MethodBase candidate)
		{
			ParameterInfo[] parameters = candidate.GetParameters();
			if (candidate.Name != definition.Name || parameters.Length != definition.Parameters.Count || candidate.IsStatic == definition.HasThis)
				return false;
			Type[] methodArguments = candidate.IsGenericMethodDefinition ? candidate.GetGenericArguments() : [];
			if (methodArguments.Length != definition.GenericParameters.Count)
				return false;
			return parameters.Select(p => p.ParameterType).SequenceEqual(definition.Parameters.Select(p => Type(p.ParameterType, typeArguments, methodArguments)))
				&& (candidate is not MethodInfo method || method.ReturnType == Type(definition.ReturnType, typeArguments, methodArguments));
		}
	}
}
