using System.Collections.Generic;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>How a player begins a move, and what they cannot do in the meantime.</summary>
/// <param name="Key">Null when only code begins it.</param>
/// <param name="StopsItems">No weapons and tools until the recovery.</param>
/// <param name="BreaksWhenHurt">A hit breaks it off during the windup.</param>
public sealed record Control(ModKeybind Key = null, bool StopsItems = true, bool BreaksWhenHurt = true);

/// <summary>A move of a player. Write a class, and it exists. Weapons of the game and of other mods work as before.</summary>
public abstract class PlayerMove : Move<Player>, ILoadable
{
	/// <summary>Such as "F". Players can change it in the controls. Null when only code begins it.</summary>
	public virtual string DefaultKey => null;
	public virtual bool StopsItems => true;
	public virtual bool BreaksWhenHurt => true;

	public virtual void Load(Mod mod) => Controls.Add(mod, GetType().Name, this, DefaultKey, StopsItems, BreaksWhenHurt);
	public virtual void Unload() { }
}

/// <summary>Which key begins which move.</summary>
public static class Controls
{
	private static readonly Dictionary<Move<Player>, Control> all = new();
	private static readonly List<(ModKeybind Key, Move<Player> Move)> keys = new();
	private static readonly Control none = new();

	static Controls() => Cleaner.Add(() =>
	{
		all.Clear();
		keys.Clear();
	});

	internal static IReadOnlyList<(ModKeybind Key, Move<Player> Move)> Keys => keys;

	public static Control Of(Move<Player> move) => all.GetValueOrDefault(move, none);

	/// <summary>For combined moves. Call it in the Load of a mod.</summary>
	public static TMove Add<TMove>(Mod mod, string name, TMove move, string defaultKey = null, bool stopsItems = true, bool breaksWhenHurt = true) where TMove : Move<Player>
	{
		Moves<Player>.Add(mod, name, move);
		ModKeybind key = defaultKey == null ? null : KeybindLoader.RegisterKeybind(mod, name, defaultKey);
		all.Add(move, new Control(key, stopsItems, breaksWhenHurt));
		if (key != null)
			keys.Add((key, move));
		return move;
	}
}

/// <summary>Lets players do their moves. The computer of the player decides, as with everything a player does in this game; the others show the same.</summary>
public sealed class PlayerActor : ModPlayer
{
	private Performer<Player> performer;

	public Performer<Player> Performer
	{
		get
		{
			if (performer != null)
				return performer;
			performer = new Performer<Player>(Player);
			performer.Began += run => Tell(run);
			performer.Ended += (_, isDone) =>
			{
				if (!isDone)
					Tell(null);
			};
			return performer;
		}
	}

	private bool isTold; // By another computer, so it must not be told again.

	public static Performer<Player> Of(Player player) => player.GetModPlayer<PlayerActor>().Performer;

	private void Tell(Run<Player> run)
	{
		if (!isTold && Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
			Packets.SendMove(Player.whoAmI, performer.Number, run);
	}

	/// <summary>Another computer says what this player does. Null for nothing.</summary>
	internal void Follow(Move<Player> move, Vector2 aim, int seed, int number)
	{
		isTold = true;
		try
		{
			if (move == null)
				Performer.Stop();
			else
				Performer.Start(move, aim, seed, 0, number);
		}
		finally
		{
			isTold = false;
		}
	}

	private bool CanAct => !Player.dead && !Player.CCed && !Player.ghost;

	public override void ProcessTriggers(TriggersSet triggersSet)
	{
		if (!CanAct)
			return;
		foreach ((ModKeybind key, Move<Player> move) in Controls.Keys)
		{
			if (key.JustPressed)
				Performer.Ask(move, Main.MouseWorld);
		}
	}

	public override void PreUpdateMovement()
	{
		if (performer == null)
			return;
		if (!CanAct && Player.whoAmI == Main.myPlayer && performer.Current != null)
			performer.Stop();
		performer.Update();
	}

	public override void UpdateDead() => performer?.Stop();

	public override void OnHurt(Player.HurtInfo info)
	{
		if (Player.whoAmI == Main.myPlayer && performer?.Current is { Phase: Phase.Windup } run && Controls.Of(run.Move).BreaksWhenHurt)
			performer.Stop();
	}

	public override bool CanUseItem(Item item) => performer?.Current is not Run<Player> run || run.Phase == Phase.Recover || !Controls.Of(run.Move).StopsItems;
}
