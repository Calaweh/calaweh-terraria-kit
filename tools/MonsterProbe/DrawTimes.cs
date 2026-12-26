using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>Measures how long the parts of drawing one frame take. Parts can contain each other.</summary>
public static class DrawTimes
{
	private static readonly (Type Type, string Name)[] Parts =
	{
		(typeof(Main), "DoUpdate"), (typeof(Main), "DoDraw"), (typeof(Lighting), "LightTiles"), (typeof(Main), "RenderTiles"), (typeof(Main), "RenderTiles2"),
		(typeof(Main), "RenderWalls"), (typeof(Main), "RenderBackground"), (typeof(Main), "RenderWater"), (typeof(Main), "RenderBlack"),
		(typeof(Main), "DrawBG"), (typeof(Main), "DrawNPCs"), (typeof(Main), "DrawDust"), (typeof(Main), "DrawWaters"), (typeof(Main), "DrawInterface"),
		(typeof(Main), "DrawToMap"), (typeof(Main), "DrawToMap_Section"), (typeof(Main), "DrawPlayers_AfterProjectiles"),
	};
	private static readonly long[] Started = new long[Parts.Length];
	private static readonly double[] Total = new double[Parts.Length];

	public static void Install()
	{
		for (int i = 0; i < Parts.Length; i++)
		{
			int part = i;
			MethodInfo method = Parts[i].Type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
				.Where(m => m.Name == Parts[part].Name).OrderByDescending(m => m.GetParameters().Length).FirstOrDefault();
			if (method != null)
				MonoModHooks.Modify(method, il => Measure(il, part));
		}
	}

	private static void Measure(ILContext il, int part)
	{
		var cursor = new ILCursor(il);
		cursor.EmitDelegate(() => { Started[part] = Stopwatch.GetTimestamp(); });
		while (cursor.TryGotoNext(MoveType.AfterLabel, i => i.MatchRet()))
		{
			cursor.EmitDelegate(() => { Total[part] += Stopwatch.GetElapsedTime(Started[part]).TotalMilliseconds; });
			cursor.Index++;
		}
	}

	/// <summary>Milliseconds per second for each part since the last call.</summary>
	public static string Take()
	{
		IEnumerable<string> texts = Parts.Select((part, i) => part.Name + "=" + Total[i].ToString("F1", CultureInfo.InvariantCulture)).ToArray();
		Array.Clear(Total);
		return string.Join(" ", texts);
	}
}
