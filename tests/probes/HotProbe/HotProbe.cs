using System;
using System.Collections.Generic;
using System.Linq;
using MonoMod.Cil;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace HotProbe;

public class HotProbe : Mod;

/// <summary>Prints what its methods return, twice a second. tools/hot_test.py replaces the numbers between the marks and adds members.</summary>
public class Printer : ModSystem
{
	private static readonly int AtLoad = /*load*/1/**/;
	private readonly Dictionary<string, List<int>> memory = new();
	private int count; // Must go on when methods are replaced.

	private static int fromEvent;
	private static int size;

	public override void Load()
	{
		size = /*loading*/1/**/;
		On_WorldGen.UpdateWorld += OnUpdateWorld; // Itself it runs only once, but what it registers can change.
	}

	private static void OnUpdateWorld(On_WorldGen.orig_UpdateWorld orig)
	{
		orig();
		fromEvent = /*event*/1/**/ * size;
	}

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

	private static readonly int[] Levels = { /*level*/1/**/, 2, 3, 4, 5, 6 };
	private static readonly int LevelSum = Levels.Sum(); // Has to be calculated again when the line above changes.
	private int updates;

	/// <summary>Counts how often the mod was told that it was replaced.</summary>
	public void HotReloaded() => updates++;

	private int[] Extra()
	{
		ModItem thing = ModContent.GetInstance<Thing>();
		return new[] { Thing.Defaults, thing.CanUseItem(null) ? 1 : 0, thing.CanShoot(null) ? 1 : 0, Levels[0], LevelSum, int.Parse(Language.GetTextValue("Mods.HotProbe.Number")), updates /*extra*/ };
	}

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
			Console.WriteLine("EXTRA " + string.Join(" ", Extra()));
			Console.WriteLine($"HOT {count} {CallsTiny()} {sum / 2000} {result} {total} {AtLoad} {fromEvent}");
		}
	}
}

/// <summary>Everything that a mod usually does in Load. Prints how much each part adds in one update, so that anything done twice is seen.</summary>
public class Loader : ModSystem
{
	private static readonly List<string> Registry = new() { "kept" }; // Unload empties it, but only the static constructor fills it.
	private static readonly Dictionary<string, int> Table = new();
	private static object tool = new();
	private static int amount, hooked, edited, heard, loads, more;
	private int limit = /*limit*/1/**/;
	private int ticks;
	/*field*/

	public static event Action Ticked;

	public override void Load()
	{
		loads++;
		amount = /*amount*/1/**/;
		Table.Add("amount", amount); // Fails when it is still there.
		On_WorldGen.UpdateWorld += Hook;
		IL_WorldGen.UpdateWorld += Edit;
		MonoModHooks.Add(typeof(Loader).GetMethod(nameof(Answer)), OtherAnswer);
		Ticked += Hear;
		/*more*/
	}

	public override void PostSetupContent() => Table["later"] = Table["amount"] + Registry.Count;

	public override void Unload()
	{
		Ticked -= Hear;
		Registry.Clear();
		Table.Clear();
		tool = null;
	}

	private static void Hook(On_WorldGen.orig_UpdateWorld orig) { orig(); hooked += amount; }
	private static void Edit(ILContext il)
	{
		ILCursor c = new(il);
		c.EmitLdcI4(/*edit*/1/**/);
		c.EmitDelegate((int n) => { edited += n; });
	}
	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // Otherwise the runtime copies it into its caller, past the hook.
	public static int Answer() => 10;
	private static int OtherAnswer(Func<int> orig) => orig() + /*answer*/1/**/;
	private static void Hear() => heard++;

	public override void PostUpdateEverything()
	{
		Ticked?.Invoke();
		if (++ticks % 30 == 0)
			Console.WriteLine("LOAD " + string.Join(" ", new[] { hooked, edited, heard, Answer(), Table["later"], tool == null ? 0 : 1, limit, more, loads /*show*/ }));
		(hooked, edited, heard, more) = (0, 0, 0, 0);
	}
}

public class Thing : ModItem
{
	public static int Defaults;

	public override string Texture => "Terraria/Images/Item_1";

	public override void SetStaticDefaults() => Defaults = /*defaults*/1/**/;

	/*removed*/public override bool CanShoot(Player player) => false;/**/

	/*override*/
}

/// <summary>Exist from the start and override nothing. added_test.py gives them overrides while the server runs.</summary>
public class Watcher : GlobalNPC
{
	public static int Seen;

	/*watcher*/
}

public class Guest : ModPlayer
{
	public int Count;

	/*guest*/
}

/*class*/
