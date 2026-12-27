using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MonsterKit.Tests;

/// <summary>
/// A small model checker. Tries every possible order of events on the real code, until no new state turns up, and returns the
/// shortest way to each broken rule. States are copied and compared by reading all fields, also private ones.
/// </summary>
public static class Explorer
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
	private static readonly ConcurrentDictionary<Type, FieldInfo[]> FieldsOf = new();

	public sealed record Result(int States, int Steps, bool Complete, Dictionary<string, string> Broken);

	/// <param name="events">What can happen in this state. Each returns the names of the rules that it broke.</param>
	/// <param name="lookAhead">Checked once in every state. It may change the copy that it gets.</param>
	public static Result Explore<T>(T start, Func<T, IEnumerable<(string Name, Func<T, IEnumerable<string>> Do)>> events, Func<T, string> lookAhead = null, int limit = 600_000) where T : class
	{
		var known = new ConcurrentDictionary<(ulong, ulong), bool> { [Fingerprint(start)] = true };
		var open = new List<(T State, Trace Way)> { (start, null) };
		var broken = new Dictionary<string, string>();
		int steps = 0;
		while (open.Count > 0 && known.Count < limit)
		{
			var next = new ConcurrentBag<(T, Trace)>();
			Parallel.ForEach(open, from =>
			{
				foreach ((string name, var act) in events(from.State))
				{
					T state = Copy(from.State);
					var here = new Trace(name, from.Way);
					Interlocked.Increment(ref steps);
					var rules = new List<string>(act(state));
					if (known.TryAdd(Fingerprint(state), true))
					{
						next.Add((state, here));
						if (lookAhead?.Invoke(Copy(state)) is string rule)
							rules.Add(rule);
					}
					if (rules.Count == 0)
						continue;
					lock (broken)
					{
						foreach (string r in rules)
							broken.TryAdd(r, here.ToString());
					}
				}
			});
			open = next.ToList();
		}
		return new Result(known.Count, steps, open.Count == 0, broken);
	}

	private sealed record Trace(string Name, Trace Before)
	{
		public override string ToString()
		{
			var names = new List<string>();
			for (Trace t = this; t != null; t = t.Before)
				names.Add(t.Name);
			names.Reverse();
			return string.Join(" > ", names);
		}
	}

	// Filled anew before every use, so what is left in them says nothing about the state.
	private static readonly HashSet<string> Scratch = new() { "Commander.pool", "Commander.attacks", "Director.online", "Director.attackers", "Director.alive" };

	private static FieldInfo[] Fields(Type type)
	{
		if (FieldsOf.TryGetValue(type, out FieldInfo[] known))
			return known;
		var fields = new List<FieldInfo>();
		for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
			fields.AddRange(t.GetFields(All));
		return FieldsOf[type] = fields.ToArray();
	}

	private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", All);

	public static T Copy<T>(T value) => (T)Copy(value, new Dictionary<object, object>(ReferenceEqualityComparer.Instance));

	private static object Copy(object value, Dictionary<object, object> done)
	{
		if (value == null || value is string or Delegate || value.GetType().IsValueType)
			return value;
		if (done.TryGetValue(value, out object copy))
			return copy;
		Type type = value.GetType();
		if (value is Array array)
		{
			var result = (Array)array.Clone();
			done[value] = result;
			if (!type.GetElementType()!.IsValueType)
			{
				for (int i = 0; i < result.Length; i++)
					result.SetValue(Copy(array.GetValue(i), done), i);
			}
			return result;
		}
		if (value is IEnumerable list) // List and HashSet.
		{
			object result = Activator.CreateInstance(type);
			done[value] = result;
			MethodInfo add = type.GetMethod("Add");
			foreach (object item in list)
				add!.Invoke(result, new[] { Copy(item, done) });
			return result;
		}
		copy = Clone.Invoke(value, null);
		done[value] = copy;
		foreach (FieldInfo field in Fields(type))
		{
			if (!field.FieldType.IsValueType)
				field.SetValue(copy, Copy(field.GetValue(value), done));
		}
		return copy;
	}

	private static (ulong, ulong) Fingerprint(object value)
	{
		var text = new StringBuilder();
		Write(value, text, new Dictionary<object, int>(ReferenceEqualityComparer.Instance));
		byte[] hash = System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(text.ToString()));
		return (BitConverter.ToUInt64(hash), BitConverter.ToUInt64(hash, 8));
	}

	private static void Write(object value, StringBuilder text, Dictionary<object, int> done)
	{
		if (value == null || value is string or Delegate || value.GetType().IsValueType)
		{
			text.Append(value).Append(';');
			return;
		}
		if (done.TryGetValue(value, out int number))
		{
			text.Append('#').Append(number).Append(';');
			return;
		}
		done[value] = done.Count;
		text.Append('(');
		if (value is Array array)
		{
			object empty = array.GetType().GetElementType()!.IsValueType ? Activator.CreateInstance(array.GetType().GetElementType()!) : null;
			for (int i = 0; i < array.Length; i++)
			{
				object item = array.GetValue(i);
				if (!Equals(item, empty))
				{
					text.Append(i).Append(':');
					Write(item, text, done);
				}
			}
		}
		else if (value is IEnumerable list)
		{
			if (value.GetType().GetGenericTypeDefinition() == typeof(HashSet<>)) // Its order means nothing.
				text.AppendJoin(',', list.Cast<object>().Select(o => o.ToString()).Order(StringComparer.Ordinal));
			else
			{
				foreach (object item in list)
					Write(item, text, done);
			}
		}
		else
		{
			foreach (FieldInfo field in Fields(value.GetType()))
			{
				// This clock runs on while a group waits, but only "over the limit" (3 in these tests) matters.
				if (Scratch.Contains(field.DeclaringType!.Name + "." + field.Name))
					continue;
				if (field.Name == "time")
					text.Append(Math.Min((int)field.GetValue(value)!, 4)).Append(';');
				else
					Write(field.GetValue(value), text, done);
			}
		}
		text.Append(')');
	}
}
