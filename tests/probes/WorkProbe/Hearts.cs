using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Hearts;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

/// <summary>Where people come back, and what a village lives from.</summary>
public partial class Checks
{
	private static Point AddAltar(Place place, int away = 20)
	{
		Point square = place.SpotsOf("square").First().Tile;
		AltarTile.PutNear<RevivalAltarTile>(place, new Point(square.X + away, square.Y));
		return Heart.RevivalOf(place) ?? Point.Zero;
	}

	private static bool Stands(Point ground) => Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile && tile.TileType == ModContent.TileType<RevivalAltarTile>();

	private void CheckRevival()
	{
		Place place = Build("revival");
		Persona cook = Add<Cook>(place);
		Point bed = place.SpotsOf("bed").First().Tile;
		SetHour(23);
		Live(20);

		float ComesBackAt()
		{
			Body(cook, place).NPC.SimpleStrikeNPC(9999, 1);
			Live(5);
			Say("V13", "somebody who fell stays", Body(cook, place) == null && cook.Down > 0);
			typeof(Persona).GetProperty("Down").SetValue(cook, 1);
			Live(2, () => Body(cook, place) != null);
			return Body(cook, place)?.NPC.Center.X / 16 ?? -1;
		}
		float before = ComesBackAt();
		Say("V13", $"without an altar they do not come back at the bed ({before:F0}, bed {bed.X})", Math.Abs(before - bed.X) < 4);
		Point altar = AddAltar(place);
		Say("V13", "there is no altar", Stands(altar) && place.Get<Heart>().IsStanding);
		float after = ComesBackAt();
		Say("V13", $"they do not come back at the altar ({after:F0}, altar {altar.X})", Math.Abs(after - altar.X) < 4);
		Live(40);
		Say("V13", "they do not go on with their day", Math.Abs(Body(cook, place).NPC.Center.X / 16 - bed.X) < 3);

		// The house is blown up. Nobody may be brought back into the air again and again.
		Main.player[0].Center = nowhere;
		Live(2);
		for (int x = bed.X - 5; x <= bed.X + 5; x++)
		{
			for (int y = bed.Y; y < bed.Y + 15; y++)
				Main.tile[x, y].ClearTile();
		}
		Main.player[0].Center = altar.ToWorldCoordinates(8, -24);
		Live(2, () => Body(cook, place) != null);
		float start = Body(cook, place).NPC.Center.X / 16;
		Say("V14", $"they appear in the air ({start:F0})", Math.Abs(start - altar.X) < 5);
		int lifted = 0;
		float height = Body(cook, place).NPC.Bottom.Y;
		Live(70, () =>
		{
			float now = Body(cook, place)?.NPC.Bottom.Y ?? height;
			lifted += now < height - 60 ? 1 : 0;
			height = now;
			return false;
		});
		Say("V14", $"they are lifted into the air {lifted} times", lifted == 0);
		SetHour(10);
	}

	private void CheckHeart()
	{
		Place place = Build("heart");
		Player player = Main.player[0];
		for (int i = 0; i < 3; i++)
			Add<Cook>(place);
		Point altar = AddAltar(place, 14);
		var heart = place.Get<Heart>();
		Live(3);
		NPC body = heart.Body;
		Say("R12", "nobody can hit the heart", body != null && Math.Abs(body.Bottom.X / 16 - altar.X) < 2 && Math.Abs(body.Bottom.Y / 16 - altar.Y) < 0.1f);

		// In peace.
		var sword = new Item(ItemID.IronBroadsword);
		bool CanHit() => CombinedHooks.CanPlayerHitNPCWithItem(player, sword, body) ?? !body.friendly;
		WorldGen.KillTile(altar.X, altar.Y - 1);
		WorldGen.KillTile(altar.X, altar.Y);
		Say("R12", "it can be dug up", Stands(altar) && Main.tile[altar.X, altar.Y].HasTile);
		Say("R12", "a player at peace can hit it", !CanHit());
		int slime = NPC.NewNPC(null, 100, 100, NPCID.BlueSlime);
		Say("R12", "a monster can hit it", !body.ModNPC.CanBeHitByNPC(Main.npc[slime]));
		Main.npc[slime].active = false;

		// It is remembered, and heals.
		body.life = body.lifeMax / 2;
		var saved = new TagCompound();
		heart.Save(saved);
		var again = new Heart();
		again.Load(TagIO.Clone(saved));
		Say("R12", "the damage is lost by saving", Math.Abs(saved.GetFloat("health") - 0.5f) < 0.01f);
		Days(1);
		Say("R12", $"it does not heal ({heart.Health:P0})", heart.Body == null && heart.Health is > 0.75f and < 0.95f);
		player.Center = place.SpotsOf("square").First().World - new Vector2(0, 24);
		Live(3);
		body = heart.Body;
		Say("R12", "its damage is forgotten when somebody comes back", body != null && body.life < body.lifeMax * 0.95f);

		// At war.
		place.Get<Relations>().Declare(Side.Of(player));
		Say("R12", "an enemy cannot hit it", CanHit());
		PlaceKitConfig.Rules.PlacesCanFall = false;
		body.SimpleStrikeNPC(99999, 1);
		Say("R12", "the rule does not protect it", body.active && body.life == 1 && Atlas.Find("heart") == place);
		PlaceKitConfig.Rules.PlacesCanFall = true;
		NPC[] people = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident who && who.Home == place).ToArray();
		body.SimpleStrikeNPC(99999, 1);
		Live(2);
		Say("R12", "the village stays without its heart", Atlas.Find("heart") == null && Atlas.At(altar.X, altar.Y - 1) == null && !Stands(altar));
		Say("R12", "its people stay", people.Length == 3 && !people.Any(npc => npc.active) && !body.active);
		var world = new TagCompound();
		ModContent.GetInstance<Atlas>().SaveWorldData(world);
		Say("R12", "the world could make it again", world.GetList<string>("destroyed").Contains("heart"));

		// An altar of a player, in the open.
		Place home = null;
		WorldGen.PlaceObject(altar.X, altar.Y - 1, ModContent.TileType<RevivalAltarTile>(), mute: true);
		typeof(PlaceKit.Layouts.FlagCare).GetMethod("Plant", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { altar.X, altar.Y - 1, player.name });
		ModContent.GetInstance<PlaceKit.Layouts.FlagCare>().PostUpdateWorld();
		home = Atlas.At(altar.X, altar.Y - 1);
		Say("R12", "an altar makes no home", home?.Get<Heart>().IsStanding == true && home.Get<Heart>().MayTake(player));
		WorldGen.KillTile(altar.X, altar.Y - 1);
		Say("R12", "whoever has put it there cannot take it", !Stands(altar));
		if (home != null)
			Atlas.UpdateSecond(home);
		Say("R12", "an empty home stays without its altar", home != null && Atlas.Find(home.Key) == null);
	}

	private void CheckHeartInWar()
	{
		Place one = Empty("strong", Left), two = Empty("weak", Left + 70), three = Empty("third", Left + 140);
		Bridge(Left + 55, Left + 145);
		for (int i = 0; i < 4; i++)
			Add<Sentry>(one);
		Add<Sentry>(two);
		Add<Sentry>(three);
		AddAltar(two, 10);
		AddAltar(three, 10);
		foreach (Place place in Atlas.All)
			place.Get<Storehouse>().Put(ItemID.BowlofSoup, 30);
		var (ours, theirs) = (one.Get<Wars>(), two.Get<Wars>());

		// Nobody looks: each defeat costs a part of it.
		Main.player[0].Center = nowhere;
		Days(0.01f);
		ours.Declare(two);
		int marched = ours.March(two), battles = 0;
		Days(0.6f, () => theirs.Battle != null);
		Days(0.5f, () => theirs.Battle == null);
		Note($"unseen: {marched} soldiers, score {ours.ScoreAgainst(two)}, heart {two.Get<Heart>().Health:P0}");
		Say("I24", "a defeat costs nothing, or everything", ours.ScoreAgainst(two) < 0 || two.Get<Heart>().Health is > 0.6f and < 0.72f);
		for (; battles < 12 && Atlas.Find("weak") != null; battles++)
		{
			foreach (Persona who in one.Get<Population>().All)
				SetDown(one, who, 0);
			Days(0.5f, () => one.Get<Board>().All.All(order => order is not Invade));
			ours.March(two);
			Days(0.6f, () => theirs.Battle != null || Atlas.Find("weak") == null);
			Days(0.5f, () => theirs.Battle == null || Atlas.Find("weak") == null);
		}
		Note($"unseen: gone after {battles} more battles");
		Say("I24", "a village can never be lost to another one", Atlas.Find("weak") == null);
		Say("I24", "the war goes on with nobody", !ours.IsAtWar);

		// Somebody looks: soldiers really strike it.
		foreach (Persona who in one.Get<Population>().All)
			SetDown(one, who, 0);
		Days(0.5f, () => one.Get<Board>().All.All(order => order is not Invade));
		PlaceKitConfig.Rules.HeartLife = 300;
		Bridge(Left + 55, Left + 145);
		Main.player[0].Center = three.SpotsOf("square").First().World - new Vector2(0, 24);
		int health = Main.player[0].statLife;
		Live(3);
		Say("I24", "no war", ours.Declare(three) && ours.March(three) > 0);
		int time = Live(200, () => Atlas.Find("third") == null);
		Note($"seen: gone after {time} s");
		Say("I24", "soldiers do not destroy the heart: " + About(one), Atlas.Find("third") == null && !ours.IsAtWar);
		Say("I24", "a player who only watches is hurt", Main.player[0].statLife == health);
		PlaceKitConfig.Rules.HeartLife = 6000;
		Live(120, () => !one.Get<Board>().All.Any(order => order is Invade));
		Say("I24", "the soldiers do not go home", !one.Get<Board>().All.Any(order => order is Invade));
	}
}
