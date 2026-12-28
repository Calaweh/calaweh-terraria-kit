using System;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using WorldKit.Segments;

namespace WorldKit.Seas;

/// <summary>
/// Makes the seas between the parts of a long map real oceans: zone, background, music, monsters, fishing and plants.
/// The game asks everywhere how far a column is from the end of the map. In such a sea the answer is how far it is from its middle.
/// </summary>
public class SeaRules : ModSystem
{
	private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	private const int FishingReach = 380; // Written as a number in the game.

	private static readonly (Type Type, string Name, int Places)[] questions =
	{
		(typeof(NPC), "SpawnNPC", 20), (typeof(Projectile), "FishingCheck", 2), (typeof(Projectile), "FishingCheck_RollItemDrop", 2),
		(typeof(WorldGen), "UpdateWorld_OvergroundTile", 6), (typeof(WorldGen), "SeaOatWaterCheck", 2), (typeof(WorldGen), "PlantAlch", 2),
		(typeof(WorldGen), "PlaceCatTail", 2), (typeof(WorldGen), "IsPalmOasisTree", 2),
	};

	/// <summary>How many of the places in the game's code could not be changed. 0 unless an update of the game has changed them.</summary>
	public static int Missing { get; private set; }

	public override void Load()
	{
		Missing = 0;
		On_WorldGen.oceanDepths += (orig, x, y) => orig(FromEdge(x), y);
		foreach ((Type type, string name, int places) in questions)
		{
			int changed = 0;
			if (type.GetMethod(name, Any) is MethodInfo method)
				MonoModHooks.Modify(method, il => changed = Change(il));
			if (changed == places)
				continue;
			Missing += Math.Abs(places - changed);
			Mod.Logger.Warn($"Seas between the parts of a map: {changed} of {places} places changed in {type.Name}.{name}");
		}
	}

	/// <summary>The column, or in a sea between two parts the column that is as far from the end of the map.</summary>
	public static int FromEdge(int x)
	{
		int distance = LongMap.DistanceToSeam(x);
		return distance < LongMap.SeaReach ? distance : x;
	}

	// The game compares "x < reach" and "x > width - reach". Changes x in both.
	private static int Change(ILContext il)
	{
		int changed = 0;
		var at = new ILCursor(il);
		while (at.TryGotoNext(MoveType.Before, one => IsReach(one) && !one.Next.MatchSub() || one.MatchLdsfld<Main>(nameof(Main.maxTilesX)) && IsReach(one.Next) && one.Next.Next.MatchSub()))
		{
			if (at.Prev.OpCode.Code is Code.Ldloc_S or Code.Ldloc or Code.Ldloc_0 or Code.Ldloc_1 or Code.Ldloc_2 or Code.Ldloc_3 or Code.Ldarg_0 or Code.Ldarg_1 or Code.Ldarg_S || at.Prev.MatchLdfld<FishingAttempt>("X"))
			{
				at.EmitCall(typeof(SeaRules).GetMethod(nameof(FromEdge)));
				changed++;
			}
			at.Index++;
		}
		return changed;
	}

	private static bool IsReach(Instruction one)
		=> one != null && (one.MatchLdsfld<WorldGen>(nameof(WorldGen.beachDistance)) || one.MatchLdsfld<WorldGen>(nameof(WorldGen.oceanDistance)) || one.MatchLdcI4(FishingReach) && (one.Previous.MatchLdfld<FishingAttempt>("X") || one.Previous.MatchLdsfld<Main>(nameof(Main.maxTilesX))));
}
