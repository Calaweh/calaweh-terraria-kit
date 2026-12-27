using System;
using System.Linq;
using ClassKit.Game;
using Infuser.Core;
using Infuser.Medicine;
using Infuser.Talents;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Chair;

/// <summary>A player and the chair. All computers play the injection by themselves; only the one of the player decides and gets something.</summary>
public class Sitter : ModPlayer
{
	public const int OpeningTime = 30; // Updates until the chair has unfolded.
	private const int Hurry = 3;

	private Action onStrike;
	private bool hurries;

	public Injection Injection { get; private set; }

	/// <summary>What is injected, or was injected last.</summary>
	public Drug Drug { get; private set; }

	/// <summary>The upper left tile of the chair, or null.</summary>
	public Point? Seat { get; private set; }

	/// <summary>Updates since the player sat down.</summary>
	public int SeatedFor { get; private set; }

	public bool IsReady => Seat != null && SeatedFor > OpeningTime && Injection.Stage == Stage.None;

	private bool IsOwner => Player.whoAmI == Main.myPlayer;

	public override void Initialize()
	{
		Injection = new Injection();
		(Drug, Seat, SeatedFor, onStrike) = (null, null, 0, null);
	}

	/// <summary>Who sits on this chair, or null.</summary>
	public static Player On(Point corner)
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (!player.dead && FindSeat(player) == corner)
				return player;
		}
		return null;
	}

	private static Point? FindSeat(Player player)
	{
		if (!player.sitting.isSitting)
			return null;
		Point place = (player.Bottom + new Vector2(0, -2)).ToTileCoordinates(); // As the game does it.
		return ChairTile.CornerAt(place.X, place.Y);
	}

	// What the player wants. Only on their computer.

	public bool TryInject(Drug drug, Action whenItStrikes)
	{
		if (!IsReady || Player.Build().InCombat || !Injection.Start())
			return false;
		(Drug, onStrike) = (drug, whenItStrikes);
		Infuser.Send(Player, drug);
		return true;
	}

	public Answer Ask(Talent talent) => TalentRules.Ask(Player, talent, Seat is Point corner ? ChairTile.Grade(corner) : 0);

	public bool TryChoose(Talent talent)
		=> Ask(talent) == Answer.Ready && TryInject(Drug ?? ModContent.GetInstance<Adrenaline>(), () => TalentRules.Give(Player, talent));

	public bool CanTake(Drug drug) => Seat is Point corner && drug.Grade <= ChairTile.Grade(corner) && !Player.Build().IsUnlocked(drug.Meter);

	public bool TryTake(Drug drug) => CanTake(drug) && TryInject(drug, () => drug.OnInjected(Player));

	/// <summary>From another computer.</summary>
	internal void Hear(Drug drug)
	{
		if (drug == null)
			Injection.Stop();
		else if (Injection.Start())
			Drug = drug;
	}

	// Every update.

	public override void SetControls()
	{
		// Somebody who held jump to hurry does not want to leave when the clamps open.
		hurries = Player.controlJump && (Injection.Holds || hurries);
		if (hurries)
			Player.controlJump = false;
		if (!Injection.Holds)
			return;
		Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = Player.controlJump = false;
		Player.controlUseItem = Player.controlUseTile = Player.controlHook = Player.controlMount = Player.controlThrow = false;
	}

	public override void OnHurt(Player.HurtInfo info)
	{
		if (!IsOwner || !Injection.Holds)
			return;
		Injection.Stop();
		onStrike = null;
		Infuser.Send(Player, null);
	}

	public override void PostUpdate() => Follow();

	public override void UpdateDead() => Follow();

	private void Follow()
	{
		Point? before = Seat;
		Seat = Player.dead ? null : FindSeat(Player);
		SeatedFor = Seat != null && Seat == before ? SeatedFor + 1 : 0;
		if (Seat == null)
		{
			Injection.Clear();
			onStrike = null;
			return;
		}

		if (IsOwner && IsReady && Medicine.Drug.All.FirstOrDefault(drug => drug.GivenAtFirst && CanTake(drug)) is Drug first)
			TryTake(first);

		Stage stage = Injection.Stage;
		bool strikes = Injection.Tick(hurries ? Hurry : 1);
		if (!Main.dedServ && (Injection.Stage != stage || Injection.Stage == Stage.Clamp && Injection.Time == 1))
			Effects.StageBegins(Player, Injection.Stage, Drug);
		if (!strikes)
			return;
		onStrike?.Invoke();
		onStrike = null;
	}
}
