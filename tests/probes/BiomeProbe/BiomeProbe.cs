using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

public class BiomeProbe : Mod;

/// <summary>Runs every part once when the first player is there, and writes down what it has found.</summary>
public class Probe : ModSystem
{
	private static readonly List<string> lines = new();
	private static IEnumerator<int> work;
	private static int wait;
	private static bool isDone;

	public static void Check(string requirement, string text, double value, double limit = 0, string unit = "") => lines.Add(FormattableString.Invariant($"{requirement}|{text}|{value}|{limit}|{unit}"));

	/// <summary>0 is right.</summary>
	public static void Is(string requirement, string text, bool isRight) => Check(requirement, text, isRight ? 0 : 1);

	public static void Say(string text) => lines.Add("#" + text);

	/// <summary>The parts. Each gives the number of updates to wait before it goes on.</summary>
	private static IEnumerable<Func<IEnumerable<int>>> Parts => Environment.GetEnvironmentVariable("BIOME_PART") == "created" ? new Func<IEnumerable<int>>[] { Settling.Created } : new Func<IEnumerable<int>>[] { Seeing.Run, Feeling.Run, Joining.Run, Settling.Run, Filling.Run };

	private static IEnumerator<int> Work()
	{
		foreach (Func<IEnumerable<int>> part in Parts)
		{
			IEnumerator<int> steps = part().GetEnumerator();
			while (true)
			{
				try
				{
					if (!steps.MoveNext())
						break;
				}
				catch (Exception error)
				{
					Mod mod = ModContent.GetInstance<BiomeProbe>();
					mod.Logger.Error(error);
					Check("BI1", $"{part.Method.DeclaringType.Name} ended with {error.GetType().Name} {error.Message.Replace('|', ' ').Replace('\n', ' ')} {error.StackTrace?.Split('\n')[0].Trim()}", 1);
					break;
				}
				yield return steps.Current;
			}
		}
	}

	// A server has no pictures, so a player who looks around there must not ask for them.
	public override void Load() => IL_Player.UpdateBiomes += body =>
	{
		var place = new ILCursor(body);
		place.GotoNext(MoveType.After, one => one.MatchCallvirt<BiomeLoader>("UpdateBiomes"));
		place.Emit(OpCodes.Ret);
	};

	public override void PostUpdateEverything()
	{
		if (isDone || !Main.player.Any(player => player.active) || wait-- > 0)
			return;
		work ??= Work();
		if (work.MoveNext())
		{
			wait = work.Current;
			return;
		}
		isDone = true;
		string path = Environment.GetEnvironmentVariable("BIOME_RESULT");
		File.WriteAllLines(path + ".part", lines);
		File.Move(path + ".part", path, true);
	}

	/// <summary>Empties an area of the sky and returns it.</summary>
	public static Rectangle Clear(int left, int top, int width, int height)
	{
		for (int x = left; x < left + width; x++)
		{
			for (int y = top; y < top + height; y++)
				Main.tile[x, y].ClearEverything();
		}
		return new Rectangle(left, top, width, height);
	}

	public static void Fill(Rectangle area, int type)
	{
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top; y < area.Bottom; y++)
				Main.tile[x, y].ResetToType((ushort)type);
		}
	}

	/// <summary>Milliseconds for one call, the best of three rounds.</summary>
	public static double Time(int times, Action action)
	{
		double best = double.MaxValue;
		for (int round = 0; round < 3; round++)
		{
			var clock = Stopwatch.StartNew();
			for (int i = 0; i < times; i++)
				action();
			best = Math.Min(best, clock.Elapsed.TotalMilliseconds / times);
		}
		return best;
	}
}

/// <summary>Nobody is near in this test, so the game would take the monsters away.</summary>
public class Staying : GlobalNPC
{
	public override bool CheckActive(NPC npc) => false;
}
