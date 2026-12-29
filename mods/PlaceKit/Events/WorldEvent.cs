using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Places;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.ModLoader;

namespace PlaceKit.Events;

/// <summary>
/// Something that goes on in the whole world, such as a blood moon. Those of the game are written below; a mod adds its own with a class like them.
/// Places hear of it in <see cref="GlobalPlace.OnWorldEvent"/>, and <see cref="Need.During{T}"/> asks for it.
/// </summary>
public abstract class WorldEvent : PlaceContent
{
	/// <summary>Asked twice a second, on all computers. So it must be something that all of them know, as they know the events of the game.</summary>
	public abstract bool IsOn { get; }
}

public class BloodMoon : WorldEvent { public override bool IsOn => Main.bloodMoon; }
public class Eclipse : WorldEvent { public override bool IsOn => Main.eclipse; }
public class Raining : WorldEvent { public override bool IsOn => Main.raining; }
public class SlimesFall : WorldEvent { public override bool IsOn => Main.slimeRain; }

/// <summary>The pumpkin moon or the frost moon.</summary>
public class MoonWaves : WorldEvent { public override bool IsOn => Main.pumpkinMoon || Main.snowMoon; }

/// <summary>An army of the game, such as pirates, whichever it is.</summary>
public class Invasion : WorldEvent { public override bool IsOn => Main.invasionType != 0; }

public class CrystalDefence : WorldEvent { public override bool IsOn => DD2Event.Ongoing; }

/// <summary>Notices when a <see cref="WorldEvent"/> begins and ends. Every computer sees it by itself, so nothing is sent.</summary>
public class WorldEvents : ModSystem
{
	private const int Every = 30; // Updates.

	private static bool[] wasOn = Array.Empty<bool>();

	public override void PostUpdateWorld()
	{
		if (Main.netMode != Terraria.ID.NetmodeID.MultiplayerClient && Main.GameUpdateCount % Every == 0)
			Look();
	}

	public override void PostUpdateEverything()
	{
		if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient && Main.GameUpdateCount % Every == 0) // They do not calculate the world.
			Look();
	}

	/// <summary>Runs by itself; only tests need to call it.</summary>
	public static void Look()
	{
		IReadOnlyList<PlaceContent> all = PlaceContent.All<WorldEvent>();
		if (wasOn.Length != all.Count)
			wasOn = new bool[all.Count];
		for (int i = 0; i < all.Count; i++)
		{
			var what = (WorldEvent)all[i];
			if (what.IsOn == wasOn[i])
				continue;
			wasOn[i] = !wasOn[i];
			foreach (Place place in Atlas.All.ToList()) // Whoever hears it may add or remove places.
				Atlas.ForGlobals(global => global.OnWorldEvent(place, what, wasOn[i]));
		}
	}

	public override void ClearWorld() => wasOn = Array.Empty<bool>();
}
