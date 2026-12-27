using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using ReLogic.Utilities;

namespace BigWorld;

/// <summary>Makes shorter copies of vanilla's list of desert clusters. Its types are private, so this works through reflection.</summary>
internal sealed class NearbyClusters
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static FieldInfo width, height, position, items, size;

	private readonly IList clusters;
	private readonly double[] x; // Vanilla measures the distance to the first block of a cluster.

	/// <summary>False when the types are not as expected.</summary>
	public static bool Prepare(Type group)
	{
		if (group.BaseType is not { IsGenericType: true } list || list.GetGenericTypeDefinition() != typeof(List<>))
			return false;
		Type cluster = list.GetGenericArguments()[0];
		if (cluster.BaseType is not { IsGenericType: true } blocks || blocks.GetGenericTypeDefinition() != typeof(List<>))
			return false;
		width = group.GetField("Width", All);
		height = group.GetField("Height", All);
		position = blocks.GetGenericArguments()[0].GetField("Position", All);
		items = list.GetField("_items", All);
		size = list.GetField("_size", All);
		return width != null && height != null && items != null && size != null && position?.FieldType == typeof(Vector2D);
	}

	public NearbyClusters(object group)
	{
		clusters = (IList)group;
		x = new double[clusters.Count];
		for (int i = 0; i < x.Length; i++)
			x[i] = ((Vector2D)position.GetValue(((IList)clusters[i])[0])).X;
	}

	public int Width => (int)width.GetValue(clusters);

	/// <param name="numbers">Where each cluster of the result is in the full list.</param>
	public object Between(double left, double right, out int[] numbers)
	{
		var found = new List<int>();
		for (int i = 0; i < x.Length; i++)
		{
			if (x[i] >= left && x[i] <= right)
				found.Add(i);
		}

		Array array = Array.CreateInstance(items.FieldType.GetElementType(), found.Count);
		for (int i = 0; i < found.Count; i++)
			array.SetValue(clusters[found[i]], i);

		object group = RuntimeHelpers.GetUninitializedObject(clusters.GetType()); // Its constructor would invent new clusters.
		width.SetValue(group, width.GetValue(clusters));
		height.SetValue(group, height.GetValue(clusters));
		items.SetValue(group, array);
		size.SetValue(group, found.Count);
		numbers = found.ToArray();
		return group;
	}
}
