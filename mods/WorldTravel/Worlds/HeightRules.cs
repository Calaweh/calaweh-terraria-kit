using System;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel.Worlds;

/// <summary>
/// Makes the game ask the world where space and the underworld begin. Vanilla worlds and worlds of other mods get the answer they always had.
/// The number of places in each method is checked, so an update of the game that changes them is noticed.
/// </summary>
public class HeightRules : ModSystem
{
	/// <summary>Methods in which the rules were not found as expected. 0 when everything works.</summary>
	public static int Missing { get; private set; }

	public override void Load()
	{
		Missing = 0;
		IL_Liquid.Update += il => Change(il, underworld: 1); // Water dries up.
		IL_Player.Update += il => Change(il, underworld: 1, air: 2, gravity: 1);
		IL_NPC.UpdateNPC_UpdateGravity += il => Change(il, air: 1, gravity: 1);
		IL_Player.UpdateBiomes += il => Change(il, underworld: 4, sky: 2);
		IL_NPC.SpawnNPC += il => Change(il, underworld: 22, sky: 3);
		IL_NPC.SpawnWOF += il => Change(il, underworld: 2);
		IL_Projectile.FishingCheck += il => Change(il, underworld: 2, air: 1);
		IL_Main.UpdateAudio_DecideOnNewMusic += il => Change(il, underworld: 3, air: 1);
		IL_Main.UpdateAtmosphereTransparencyToSkyColor += il => Change(il, air: 1);
		IL_Main.DrawInfoAccs += il => Change(il, underworld: 1, air: 1); // What the depth meter says.
		IL_Main.DrawBlack += il => Change(il, underworld: 3);
		Terraria.GameContent.Drawing.IL_WallDrawing.DrawWalls += il => Change(il, underworld: 1);
		Terraria.Map.IL_MapHelper.CreateMapTile += il => Change(il, underworld: 1);
	}

	private static CustomWorld World => SubworldSystem.Current as CustomWorld;

	// The answers. The parameter is what the game would use.
	private static int Underworld(int row) => World is { HasUnderworld: false } ? Main.maxTilesY : row;
	private static double Sky(double row) => World is { HasSpace: false } ? -1 : row;
	private static float Air(float thickness) => World is { HasSpace: false } ? 1 : thickness;
	private static float Pull(float share) => World is { } world ? share * world.Gravity : share;

	private void Change(ILContext il, int underworld = 0, int sky = 0, int air = 0, int gravity = 0)
	{
		int layers = Insert(il, nameof(Underworld), i => i.MatchCall(typeof(Main), "get_UnderworldLayer"))
			+ Insert(il, nameof(Underworld), i => i.MatchLdsfld(typeof(Main), "maxTilesY"), i => i.MatchLdcI4(out int rows) && rows is (190 or 200 or 204 or 205 or 210 or 300), i => i.MatchSub());
		int skies = Insert(il, nameof(Sky), i => i.MatchLdsfld(typeof(Main), "worldSurface"), i => i.MatchLdcR8(out double share) && share > 0.34 && share < 0.46, i => i.MatchMul());
		int airs = Insert(il, nameof(Air), i => i.MatchLdsfld(typeof(Main), "worldSurface"), i => i.MatchLdcR8(out double share) && share is (1 or 5 or 6), i => i.MatchDiv(), i => i.MatchDiv(), i => i.MatchConvR4());
		int pulls = gravity == 0 ? 0 : Insert(il, nameof(Pull), i => i.MatchLdarg(0), i => i.MatchLdarg(0), i => i.MatchLdfld(typeof(Player), "gravity") || i.MatchCall(typeof(NPC), "get_gravity"), i => i.MatchLdloc(out _));
		if ((layers, skies, airs, pulls) == (underworld, sky, air, gravity))
			return;
		Missing++;
		Mod.Logger.Warn($"The game has changed in {il.Method.Name}: found {layers}, {skies}, {airs}, {pulls} instead of {underworld}, {sky}, {air}, {gravity}. Space or the underworld may show up in our worlds.");
	}

	/// <summary>Sends the value that these instructions leave behind through one of the answers.</summary>
	private static int Insert(ILContext il, string answer, params Func<Instruction, bool>[] pattern)
	{
		MethodInfo method = typeof(HeightRules).GetMethod(answer, BindingFlags.NonPublic | BindingFlags.Static);
		var cursor = new ILCursor(il);
		int count = 0;
		for (; cursor.TryGotoNext(MoveType.After, pattern); count++)
			cursor.Emit(OpCodes.Call, method);
		return count;
	}
}
