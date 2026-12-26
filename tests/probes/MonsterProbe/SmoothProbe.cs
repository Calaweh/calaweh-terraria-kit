using System;
using System.Globalization;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonsterKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>
/// Measures whether the frames between two updates show something new. Started with -probesmooth FRAMES_PER_SECOND.
/// Asks High FPS Plus, when it is loaded, where it draws a monster.
/// </summary>
public static class SmoothProbe
{
	private static readonly Vector2[] LastWorld = new Vector2[Main.maxNPCs], LastScreen = new Vector2[Main.maxNPCs], LastStep = new Vector2[Main.maxNPCs];
	private static readonly int[] LastFrame = new int[Main.maxNPCs], Seen = new int[Main.maxNPCs];
	private static Func<Entity, int, Vector2> offsetOf;
	private static int frame;
	private static uint lastUpdate;
	private static bool between;
	private static Vector2 lastCamera;
	// Index 0: normal monsters. Index 1: monsters that are sliding to the position the server sent.
	private static readonly int[] Frames = new int[2], Moved = new int[2], Shakes = new int[2];
	private static readonly double[] Shake = new double[2];
	private static int cameraFrames, cameraMoved;

	public static int Limit { get; private set; }

	public static void Install(int limit)
	{
		Limit = limit;
		Type snapshots = ModLoader.TryGetMod("HighFPSPlus", out Mod mod) ? mod.Code.GetType("HighFPSPlus.Smoothing.PresentationSnapshots", true) : null;
		offsetOf = snapshots?.GetMethod("Offset", BindingFlags.Public | BindingFlags.Static).CreateDelegate<Func<Entity, int, Vector2>>();
		On_Main.DrawNPCDirect += Measure;
	}

	public static void BeginFrame()
	{
		frame++;
		between = Main.GameUpdateCount == lastUpdate;
		lastUpdate = Main.GameUpdateCount;
	}

	public static void EndFrame()
	{
		if (between && Main.LocalPlayer.velocity.Length() > 1)
		{
			cameraFrames++;
			if (Main.screenPosition != lastCamera)
				cameraMoved++;
		}
		lastCamera = Main.screenPosition;
	}

	private static void Measure(On_Main.orig_DrawNPCDirect orig, Main self, SpriteBatch batch, NPC npc, bool behindTiles, Vector2 screen)
	{
		int slot = npc.whoAmI;
		if (npc.ModNPC is ICoordinatedMonster && npc.velocity.Length() > 1 && slot < Main.maxNPCs && ReferenceEquals(Main.npc[slot], npc))
		{
			// The game already added netOffset to the position here.
			Vector2 world = npc.position + (offsetOf?.Invoke(npc, slot) ?? Vector2.Zero), onScreen = world - Main.screenPosition, step = onScreen - LastScreen[slot];
			bool visible = onScreen.X > 0 && onScreen.Y > 0 && onScreen.X < Main.screenWidth && onScreen.Y < Main.screenHeight;
			Seen[slot] = LastFrame[slot] == frame - 1 ? Seen[slot] + 1 : 0;
			int kind = npc.netOffset.Length() > 0.5f ? 1 : 0;
			if (visible && between && Seen[slot] >= 1)
			{
				Frames[kind]++;
				if (Vector2.Distance(world, LastWorld[slot]) > 0.01f)
					Moved[kind]++;
			}
			if (visible && Seen[slot] >= 2)
			{
				Shakes[kind]++;
				Shake[kind] += Vector2.Distance(step, LastStep[slot]);
			}
			LastWorld[slot] = world;
			LastScreen[slot] = onScreen;
			LastStep[slot] = step;
			LastFrame[slot] = frame;
		}
		orig(self, batch, npc, behindTiles, screen);
	}

	/// <summary>Frames between updates, how many of them moved, and the average change in speed per frame, for both groups; then the camera.</summary>
	public static string Take()
	{
		string line = string.Create(CultureInfo.InvariantCulture,
			$"{Frames[0]} {Moved[0]} {Shakes[0]} {Shake[0]:F1} {Frames[1]} {Moved[1]} {Shakes[1]} {Shake[1]:F1} {cameraFrames} {cameraMoved}");
		Array.Clear(Frames);
		Array.Clear(Moved);
		Array.Clear(Shakes);
		Array.Clear(Shake);
		cameraFrames = cameraMoved = 0;
		return line;
	}
}
