using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;

namespace MonsterKit.Tests;

/// <summary>The parts of PlaceKit that need no game.</summary>
public static class PlaceTests
{
	[Test("R1")]
	public static void Index_agrees_with_asking_everybody()
	{
		var random = new Random(5);
		string[] names = Enumerable.Range(0, 60).Select(i => "p" + i).ToArray(); // The same objects each time.
		var index = new AreaIndex<string>();
		var all = new Dictionary<string, Rectangle>();
		for (int round = 0; round < 300; round++)
		{
			string name = names[random.Next(names.Length)];
			if (all.Remove(name, out Rectangle old))
				index.Remove(old, name);
			else
				index.Add(all[name] = new Rectangle(random.Next(500), random.Next(300), random.Next(1, 200), random.Next(1, 90)), name);
			for (int i = 0; i < 30; i++)
			{
				(int x, int y) = (random.Next(-10, 700), random.Next(-10, 400));
				var here = all.Where(place => place.Value.Contains(x, y)).Select(place => place.Value.Width * place.Value.Height).ToList();
				string found = index.At(x, y);
				Check.Equal(here.Count == 0 ? -1 : here.Min(), found == null ? -1 : all[found].Width * all[found].Height, "size of the place found");
			}
		}
	}

	[Test("R8")]
	public static void Wars_end_by_absence()
	{
		var ledger = new Ledger();
		Check.True(ledger.Declare("a") && !ledger.Declare("a") && ledger.Declare("event", lasting: true), "declared");
		bool isNear = false;
		for (int i = 0; i < 9; i++)
			Check.True(!ledger.Tick(side => isNear, 10, 5), "too early");
		isNear = true;
		ledger.Tick(side => isNear, 10, 5); // Came back.
		isNear = false;
		for (int i = 0; i < 9; i++)
			Check.True(!ledger.Tick(side => isNear, 10, 5), "the time begins again");
		Check.True(ledger.Tick(side => isNear, 10, 5) && !ledger.IsEnemy("a") && ledger.HoldsGrudge("a"), "peace with a grudge");
		for (int i = 0; i < 5; i++)
			ledger.Tick(side => isNear, 10, 5);
		Check.True(!ledger.HoldsGrudge("a") && ledger.IsEnemy("event"), "forgiven, but the event goes on");
		Check.True(ledger.MakePeace("event", 0) && !ledger.HoldsGrudge("event"), "ends without a grudge");
	}

	[Test("R9")]
	public static void Only_aimed_attacks_are_meant()
	{
		foreach (Attack attack in Enum.GetValues<Attack>())
		{
			Check.True(AttackRules.IsMeant(attack, isMarked: true), "a marked target is always meant");
			Check.Equal(attack is Attack.Swing or Attack.Shot, AttackRules.IsMeant(attack, isMarked: false), attack.ToString());
		}
	}
}
