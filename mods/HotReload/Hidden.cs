using System;
using System.Linq;
using System.Reflection;

namespace HotReload;

/// <summary>Reaches members of tModLoader that are not public. A missing one gives an error that names it, and then the mods are loaded again.</summary>
internal static class Hidden
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

	public static Type Type(string name) => typeof(Terraria.Main).Assembly.GetType(name) ?? throw new TypeLoadException(name);

	public static T Get<T>(Type type, string name, object owner = null) => (T)(Find(type, name) switch
	{
		FieldInfo field => field.GetValue(owner),
		PropertyInfo property => property.GetValue(owner),
		_ => throw new MissingMemberException(type.FullName, name),
	});

	public static void Set(Type type, string name, object value, object owner = null)
	{
		if (Find(type, name) is FieldInfo field)
			field.SetValue(owner, value);
		else if (Find(type, name) is PropertyInfo property)
			property.GetSetMethod(nonPublic: true).Invoke(owner, [value]);
		else
			throw new MissingMemberException(type.FullName, name);
	}

	public static object Call(Type type, string name, object owner = null, params object[] arguments)
	{
		for (Type t = type; t != null; t = t.BaseType)
		{
			MethodInfo method = t.GetMethods(All).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == arguments.Length && !m.ContainsGenericParameters);
			if (method != null)
				return method.Invoke(owner, BindingFlags.DoNotWrapExceptions, null, arguments, null);
		}
		throw new MissingMethodException(type.FullName, name);
	}

	private static MemberInfo Find(Type type, string name)
	{
		for (Type t = type; t != null; t = t.BaseType)
		{
			MemberInfo found = (MemberInfo)t.GetField(name, All) ?? t.GetProperty(name, All);
			if (found != null)
				return found;
		}
		return null;
	}
}
