using System.Reflection;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using PerfKit;
using Terraria;
using Terraria.GameContent.Biomes.Desert;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace BigWorld;

/// <summary>
/// Runs the slowest part of world generation, the underground desert, on all cores.
/// Every tile there is computed independently, and vanilla already takes the area to fill as a parameter.
/// Vanilla also looks at every cluster for every tile, only to skip those further away than <see cref="Reach"/>.
/// Here each strip gets a list without the clusters that all its tiles would skip, so the result stays the same.
/// </summary>
public class ParallelDesertSystem : ModSystem
{
	private const int VanillaRandomModifier = 57005;

	private const double Reach = 10;

	/// <summary>The clusters near the strip that this thread works on, as their numbers in the full list. Vanilla uses the number.</summary>
	[System.ThreadStatic]
	private static int[] numbers;

	private static readonly object BoundsLock = new();

	// ClusterGroup and PostPlacementEffect[,] are private vanilla types.
	private delegate void PlaceArea(DesertDescription description, object clusters, Rectangle area, object postEffects, Point postEffectOffset);
	private delegate void PlaceAreaHook(PlaceArea orig, DesertDescription description, object clusters, Rectangle area, object postEffects, Point postEffectOffset);

	public override void Load()
	{
		MethodInfo method = typeof(DesertDescription).Assembly
			.GetType("Terraria.GameContent.Biomes.Desert.DesertHive")
			?.GetMethod("PlaceClustersArea", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
		if (method == null)
		{
			Mod.Logger.Warn("DesertHive.PlaceClustersArea not found; the desert will generate on one core.");
			return;
		}

		bool edited = false;
		MonoModHooks.Modify(method, il => edited = VaryRandomPerStrip(il));
		if (!edited)
		{
			Mod.Logger.Warn("DesertHive.PlaceClustersArea has changed; the desert will generate on one core.");
			return;
		}

		bool shorter = false;
		if (NearbyClusters.Prepare(method.GetParameters()[1].ParameterType))
			MonoModHooks.Modify(method, il => shorter = UseFullNumbers(il));
		if (!shorter)
			Mod.Logger.Warn("DesertHive's clusters have changed; every strip will look at all of them.");
		shortLists = shorter;

		On_WorldGen.UpdateDesertHiveBounds += LockBounds;
		MonoModHooks.Add(method, (PlaceAreaHook)PlaceInStrips);
	}

	private static bool shortLists;

	private static void PlaceInStrips(PlaceArea orig, DesertDescription description, object clusters, Rectangle area, object postEffects, Point postEffectOffset)
	{
		// This seed type uses the shared WorldGen.genRand for every tile, which is not thread-safe.
		if (WorldGen.remixWorldGen)
		{
			orig(description, clusters, area, postEffects, postEffectOffset);
			return;
		}

		NearbyClusters nearby = shortLists ? new NearbyClusters(clusters) : null;
		// Vanilla's own way to go from a tile to the coordinates of the clusters.
		double ToCluster(int x) => (x - description.Hive.X - description.BlockScale.X / 2) / description.Hive.Width * nearby.Width;

		ParallelStrips.Run(area, strip =>
		{
			object seen = nearby?.Between(ToCluster(strip.Left) - Reach, ToCluster(strip.Right - 1) + Reach, out numbers) ?? clusters;
			orig(description, seen, strip, postEffects, new Point(postEffectOffset.X + strip.X - area.X, postEffectOffset.Y));
			numbers = null;
		});
	}

	// "nearest = i" becomes "nearest = the number of i in the full list".
	private static bool UseFullNumbers(ILContext il)
	{
		var c = new ILCursor(il);
		int i = -1, nearest = -1;
		// if (weight > best) { if (best > second) second = best; best = weight; nearest = i; }
		if (!c.TryGotoNext(MoveType.Before, x => x.MatchLdloc(out i), x => x.MatchStloc(out nearest), x => x.MatchBr(out _), x => x.MatchLdloc(out _), x => x.MatchLdloc(out _), x => x.MatchBleUn(out _)))
			return false;
		c.Index++;
		c.EmitDelegate((int index) => numbers == null ? index : numbers[index]);
		return true;
	}

	// Each call restarts the same random sequence, so without this every strip would repeat one pattern.
	private static bool VaryRandomPerStrip(ILContext il)
	{
		var c = new ILCursor(il);
		if (!c.TryGotoNext(MoveType.After, i => i.MatchLdcI4(VanillaRandomModifier), i => i.MatchConvI8()))
			return false;

		c.EmitLdarg2();
		c.EmitDelegate((long modifier, Rectangle area) => modifier + area.X);
		return true;
	}

	private static void LockBounds(On_WorldGen.orig_UpdateDesertHiveBounds orig, int x, int y)
	{
		// The bounds only ever grow, so a tile inside a stale copy is inside the real ones too.
		if (x >= GenVars.desertHiveLeft && x <= GenVars.desertHiveRight && y >= GenVars.desertHiveHigh && y <= GenVars.desertHiveLow)
			return;

		lock (BoundsLock)
			orig(x, y);
	}
}
