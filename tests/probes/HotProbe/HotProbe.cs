using System;
using System.Collections.Generic;
using System.Linq;
using Terraria.ModLoader;

namespace HotProbe;

public class HotProbe : Mod;

/// <summary>Prints what its methods return, twice a second. tools/hot_test.py replaces the numbers between the marks and adds members.</summary>
public class Printer : ModSystem
{
	private static readonly int AtLoad = /*load*/1/**/;
	private readonly Dictionary<string, List<int>> memory = new();
	private int count; // Must go on when methods are replaced.

	private static int Tiny() => /*tiny*/1/**/;
	private static int CallsTiny() => Tiny() * 10;

	private int Complicated(ref int total, string text, params int[] numbers)
	{
		try
		{
			if (!memory.TryGetValue(text, out List<int> list))
				memory[text] = list = new List<int>();
			list.Add(count);
			if (list.Count > 3)
				list.RemoveAt(0);
			foreach (int number in numbers.Where(n => n > 0).Select(n => n + 1))
				total += number * /*complicated*/1/**/;
			object nothing = null;
			return nothing.GetHashCode();
		}
		catch (NullReferenceException) when (list_is_kept(text))
		{
			return (text, total) switch { ("a", > 5) => /*complicated*/1/**/ + 100, ("a", _) => 7, _ => 8 };
		}
		finally
		{
			total++;
		}
	}

	private bool list_is_kept(string text) => memory[text].Count > 0;

	/*member*/

	public override void PostUpdateEverything()
	{
		int sum = 0;
		for (int i = 0; i < 2000; i++) // Enough for the runtime to optimise and inline.
			sum += CallsTiny() - Tiny();
		count++;
		if (count % 30 == 0)
		{
			int total = 0;
			int result = Complicated(ref total, "a", 1, 2, -3);
			Console.WriteLine($"HOT {count} {CallsTiny()} {sum / 2000} {result} {total} {AtLoad}");
		}
	}
}
