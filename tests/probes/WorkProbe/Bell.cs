using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Bells;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorkProbe;

/// <summary>The alarm of a village: what rings the bell, what a shout does without one, and when it ends.</summary>
public partial class Checks
{
	private void CheckBell()
	{
		Place place = Build("bell");
		var watchman = Add<Watchman>(place);
		var cook = Add<Cook>(place);
		bool isHung = BellTile.PutNear(place, place.SpotsOf("square").First().Tile);
		Say("R13", "no bell could be hung", isHung && place.SpotsOf(Alarm.Spot).Any());
		Point bell = place.SpotsOf(Alarm.Spot).First().Tile;
		Live(3);
		void Zombies(int count, int away, int life = 0)
		{
			foreach (NPC old in Main.ActiveNPCs)
			{
				if (old.type == NPCID.Zombie)
					old.active = false;
			}
			for (int i = 0; i < count; i++)
			{
				NPC monster = NPC.NewNPCDirect(null, (int)Body(watchman, place).NPC.Center.X + away * 16 + i * 20, Floor * 16, NPCID.Zombie);
				if (life > 0)
					monster.lifeMax = monster.life = life;
			}
		}
		void Rest() // Until the danger and the quiet time after it have passed.
		{
			Zombies(0, 0);
			Live(100, () => place.State is Calm);
			Live(62);
		}

		Zombies(1, 25);
		Live(4);
		Say("R13", "one zombie alarms the village", place.State is Calm);

		// Out of sight for a moment: the guard still goes there, but not for ever.
		Alarm alarm = place.Get<Alarm>();
		Vector2 post = Body(watchman, place).NPC.Center;
		Zombies(3, 25);
		Live(1);
		bool isGoing = alarm.Ringer >= 0;
		Zombies(0, 0);
		Live(1);
		Say("R13", "a guard forgets the enemies as soon as they are out of sight", isGoing && (alarm.Ringer >= 0 || place.State is Alert));
		Live(10, () => place.State is Alert); // They may still ring it.
		Rest();
		Zombies(3, 25);
		Live(1);
		isGoing = alarm.Ringer >= 0;
		Atlas.SetState<Attacked>(place);
		Live(1);
		Say("R13", "a guard still runs to the bell although the village is attacked already", isGoing && alarm.Ringer < 0);
		Zombies(0, 0);
		Atlas.SetState<Calm>(place);
		Live(8);
		Body(watchman, place).NPC.Center = post; // Not beside the bell already.

		Zombies(3, 25);
		int took = Live(20, () => place.State is Alert);
		float from = Body(watchman, place).NPC.Distance(bell.ToWorldCoordinates(16, -8));
		Note($"the bell was rung after {took} s, by somebody {from / 16:F1} tiles from it");
		Say("R13", "three zombies do not make the guard ring the bell", place.State is Alert && from < 6 * 16);

		foreach (NPC monster in Main.ActiveNPCs) // So that the guard does not beat them in the meantime.
		{
			if (monster.type == NPCID.Zombie)
				monster.lifeMax = monster.life = 100_000;
		}
		Live(40);
		Note($"zombies {Main.npc.Count(npc => npc.active && npc.type == NPCID.Zombie)}, guard down {Body(watchman, place)?.IsDown}, state {place.State.Name}");
		Say("R15", "the alarm ends although the enemies are still there", place.State is Alert);
		Zombies(0, 0);
		took = Live(45, () => place.State is Calm);
		Say("R15", $"the alarm does not end half a minute after they are gone: {took} s", place.State is Calm && took is >= 25 and <= 35);
		Zombies(3, 25);
		Live(20);
		Say("R15", "it rings again at once", place.State is Calm);

		Rest();
		Zombies(1, 25, PlaceKitConfig.Rules.AlarmLife);
		Live(20, () => place.State is Alert);
		Say("R13", "one strong enemy does not alarm the village", place.State is Alert);

		Rest();
		WorldGen.KillTile(bell.X, bell.Y - 1, noItem: true);
		Live(2);
		Say("R14", "a bell that was taken down still counts", !place.SpotsOf(Alarm.Spot).Any());
		Zombies(3, 45);
		Live(3);
		Say("R14", "without a bell they shout for enemies that are far", place.State is Calm);
		Zombies(3, 15);
		Live(3);
		Say("R14", "without a bell nobody shouts", place.State is Alert);

		Rest();
		Vector2 home = Body(cook, place).NPC.Center;
		Body(cook, place).NPC.Center = new Vector2((Left - 60) * 16, home.Y);
		NPC far = NPC.NewNPCDirect(null, 100, 100, NPCID.Zombie);
		ModContent.GetInstance<AlarmHits>().OnHitNPC(far, Body(cook, place).NPC, default);
		far.active = false;
		Live(1);
		Say("R16", "somebody who is hit far from home alarms the village", place.State is Calm);
		Body(cook, place).NPC.Center = home;
		NPC biter = NPC.NewNPCDirect(null, 100, 100, NPCID.Zombie);
		ModContent.GetInstance<AlarmHits>().OnHitNPC(biter, Body(cook, place).NPC, default);
		biter.active = false;
		Live(2);
		Say("R16", "somebody who is hit by a monster calls in vain", place.State is Alert);

		Rest();
		NPC archer = NPC.NewNPCDirect(null, 100, 100, NPCID.Zombie);
		Projectile Shoot(IEntitySource source) => Projectile.NewProjectileDirect(source, home, Vector2.Zero, ProjectileID.WoodenArrowHostile, 1, 0);
		Projectile own = Shoot(Body(watchman, place).NPC.GetSource_FromAI()), arrow = Shoot(archer.GetSource_FromAI());
		archer.active = false;
		ModContent.GetInstance<AlarmHits>().OnHitByProjectile(Body(cook, place).NPC, own, default, 1);
		Live(1);
		Say("R16", "an arrow of their own guard alarms the village", place.State is Calm);
		ModContent.GetInstance<AlarmHits>().OnHitByProjectile(Body(cook, place).NPC, arrow, default, 1);
		(own.active, arrow.active) = (false, false);
		Live(2);
		Say("R16", "somebody who is shot by a monster calls in vain", place.State is Alert);

		Zombies(0, 0);
		Atlas.Remove(place);
	}
}
