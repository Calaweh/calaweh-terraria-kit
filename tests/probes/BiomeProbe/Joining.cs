using System;
using System.Collections.Generic;
using System.Linq;
using BiomeKit;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

/// <summary>A biome in layers, in which the air runs out more quickly the deeper it gets.</summary>
public class Shaft : Biome
{
	public static int Left, Top;
	protected override Trait MakeTrait() => Trait.When(spot => Math.Abs(spot.Tile.X - Left) < 20) & Trait.Rows(() => Top, () => Top + 90);
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<Gloom>(), 0.3f) };
}

public class UpperShaft : Layer
{
	public override Biome Of => ModContent.GetInstance<Shaft>();
	public override int Depth => 1;
	protected override Trait MakePlace() => Trait.Deeper(() => Shaft.Top, () => Shaft.Top + 30);
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<ThinAir>(), 0.4f) };
}

public class MiddleShaft : Layer
{
	public override Biome Of => ModContent.GetInstance<Shaft>();
	public override int Depth => 2;
	protected override Trait MakePlace() => Trait.Deeper(() => Shaft.Top + 30, () => Shaft.Top + 60);
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<ThinAir>(), 0.7f) };
}

public class LowerShaft : Layer
{
	public override Biome Of => ModContent.GetInstance<Shaft>();
	public override int Depth => 3;
	protected override Trait MakePlace() => Trait.Deeper(() => Shaft.Top + 60, () => Shaft.Top + 90);
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<ThinAir>()), new Exposure(ModContent.GetInstance<Cold>(), 0.5f) };
}

/// <summary>Where the garden and the thicket are at the same time.</summary>
public class WildGarden : Mix
{
	public override Biome First => ModContent.GetInstance<Garden>();
	public override Biome Second => ModContent.GetInstance<Thicket>();
}

/// <summary>Between two biomes of the game.</summary>
public class ColdDunes : Between
{
	public override Biome First => VanillaBiomes.Snow;
	public override Biome Second => VanillaBiomes.Desert;
}

public static class Joining
{
	public static IEnumerable<int> Run()
	{
		var layers = new Layer[] { ModContent.GetInstance<UpperShaft>(), ModContent.GetInstance<MiddleShaft>(), ModContent.GetInstance<LowerShaft>() };
		Shaft shaft = ModContent.GetInstance<Shaft>();
		ThinAir air = ModContent.GetInstance<ThinAir>();
		Rectangle sky = Probe.Clear(Main.maxTilesX / 2 + 300, 60, 200, 140);
		(Shaft.Left, Shaft.Top) = (sky.Center.X, sky.Top + 20);
		Player who = Seeing.Visitor(new Point(Shaft.Left, Shaft.Top - 15));
		Probe.Is("BI12", "no layer outside of the biome", !layers.Any(Seeing.Look(who).In));

		// BI12: one layer at a time, and never easier farther down.
		int wrongCount = 0, wrongLayer = 0, easier = 0;
		float last = 0;
		for (int depth = 2; depth < 90; depth++)
		{
			who.Center = new Point(Shaft.Left, Shaft.Top + depth).ToWorldCoordinates();
			Reading here = Seeing.Look(who);
			wrongCount += here.In(shaft) && layers.Count(here.In) == 1 ? 0 : 1;
			int expected = Math.Min(2, depth / 30);
			if (depth % 30 > 5)
				wrongLayer += here.In(layers[expected]) ? 0 : 1;
			who.Hazards().Clear();
			who.Hazards().Aim(here, who, Affected.Players);
			for (int i = 0; i < 200; i++)
				who.Hazards().Pass(1);
			easier += who.Hazards()[air] >= last - 0.001f ? 0 : 1;
			last = who.Hazards()[air];
		}
		Probe.Check("BI12", "depths without exactly one layer", wrongCount);
		Probe.Check("BI12", "depths with the wrong layer", wrongLayer);
		Probe.Check("BI12", "depths with more air than above them", easier);
		Probe.Is("BI12", "at the bottom the air is gone, and the hazards of the whole biome are there too", last > 0.95f && who.Hazards()[ModContent.GetInstance<Cold>()] > 0.4f && Math.Abs(who.Hazards()[ModContent.GetInstance<Gloom>()] - 0.3f) < 0.01f);
		int changes = 0;
		Layer now = null;
		for (int i = 0; i < 30; i++)
		{
			who.Center = new Point(Shaft.Left, Shaft.Top + 30 + i % 2 * 2 - 1).ToWorldCoordinates();
			Layer next = layers.First(Seeing.Look(who).In);
			changes += now != null && next != now ? 1 : 0;
			now = next;
		}
		Probe.Check("BI12", "times the layer changed at the edge of two", changes, 1);

		// BI13: a mix takes the place of both.
		(Biome garden, Biome thicket, Biome wild) = (ModContent.GetInstance<Garden>(), ModContent.GetInstance<Thicket>(), ModContent.GetInstance<WildGarden>());
		Shaft.Left = -999;
		Point middle = sky.Center;
		Probe.Fill(new Rectangle(middle.X - 20, middle.Y + 3, 20, 40), TileID.HayBlock);
		Ecology.Renew();
		Reading only = Ecology.At(middle);
		bool alone = only.In(garden) && !only.In(wild) && only.Active(garden) > 0;
		Probe.Fill(new Rectangle(middle.X, middle.Y + 3, 20, 40), TileID.Asphalt);
		Ecology.Renew();
		Reading both = Ecology.At(middle);
		Probe.Is("BI13", "one alone is as always", alone);
		Probe.Is("BI13", "where both are there is the mix, and they still count", both.In(wild) && both.In(garden) && both.In(thicket));
		Probe.Is("BI13", "their own parts rest meanwhile", both.Active(garden) == 0 && both.Active(thicket) == 0 && both.Active(wild) > 0);
		who.Center = middle.ToWorldCoordinates();
		who.Hazards().Clear();
		who.Hazards().Aim(Seeing.Look(who), who, Affected.Players);
		who.Hazards().Pass(60);
		Probe.Check("BI13", "hazards of a covered biome", who.Hazards()[ModContent.GetInstance<Itch>()]);

		// Between two biomes that are not complete where they meet.
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Probe.Fill(new Rectangle(sky.Left + 60, middle.Y, 40, 25), TileID.SnowBlock);
		Probe.Fill(new Rectangle(sky.Left + 100, middle.Y, 40, 25), TileID.Sand);
		Ecology.Renew();
		Biome dunes = ModContent.GetInstance<ColdDunes>();
		Reading border = Ecology.At(new Point(sky.Left + 100, middle.Y));
		Probe.Is("BI13", "between snow and desert, though each has too little there", border.In(dunes) && !border.In(VanillaBiomes.Snow) && !border.In(VanillaBiomes.Desert));
		Probe.Clear(sky.Left + 100, middle.Y, 40, 25);
		Ecology.Renew();
		Probe.Is("BI13", "not with only one of them", !Ecology.At(new Point(sky.Left + 100, middle.Y)).In(dunes));
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Ecology.Renew();

		// Where two biomes meet on the surface of the real world.
		Biome[] wide = { VanillaBiomes.Snow, VanillaBiomes.Desert, VanillaBiomes.Jungle, VanillaBiomes.Forest, VanillaBiomes.Ocean };
		int met = 0, misplaced = 0;
		for (int i = 0; i < wide.Length; i++)
		{
			for (int j = i + 1; j < wide.Length; j++)
			{
				foreach (Point place in Surface.Meetings(wide[i], wide[j]))
				{
					met++;
					bool isNear = new[] { i, j }.All(k => Enumerable.Range(-9, 19).Any(step => Ecology.At(new Point(place.X + step * 16, Surface.RowAt(place.X + step * 16))).In(wide[k])));
					misplaced += isNear ? 0 : 1;
				}
			}
			yield return 0;
		}
		Probe.Check("BI13", "missing places where biomes meet on the surface", Math.Max(0, 4 - met));
		Probe.Check("BI13", "such places without both biomes near them", misplaced);
		Probe.Say($"{met} places where two biomes meet");
		double time = Probe.Time(20, () => { Ecology.Renew(); Surface.Meetings(VanillaBiomes.Snow, VanillaBiomes.Forest); });
		Probe.Say(FormattableString.Invariant($"looking for them takes {time:0.0} ms"));
		Ecology.Renew();
	}
}
