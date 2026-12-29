using System;
using System.Linq;
using System.Reflection;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

/// <summary>Talking somebody's price down.</summary>
public partial class Checks
{
	private void CheckBargains()
	{
		Place place = BuildLawtown("bargains", 2);
		Player player = Main.player[0];
		Live(3);
		Persona[] cooks = place.Get<Population>().All.ToArray();
		var talk = new Talk(player, Body(cooks[0], place), 1);
		var other = new Talk(player, Body(cooks[1], place), 1);
		var haggle = place.Get<Haggle>();
		var favour = place.Get<Favour>();
		var roll = typeof(Haggle).GetField("Roll", BindingFlags.Static | BindingFlags.NonPublic);
		var before = (Func<float>)roll.GetValue(null);
		int Price(Talk with) => ModContent.GetInstance<HireWoodcutter>().PriceFor(with);
		int Offered(Talk with) => PlaceContent.All<Topic>().OfType<Bargain>().Count(topic => topic.Fits(with));
		int usual = Price(talk);

		roll.SetValue(null, (Func<float>)(() => 0));
		string said = ModContent.GetInstance<HaggleGently>().Serve(talk, 0, out bool works).ToString();
		Say("R17", $"asking politely does not take a tenth off: {Price(talk)} of {usual}, \"{said}\"", works && Math.Abs(Price(talk) - usual * 0.9f) <= 2 && said.Length > 0);
		Say("R17", "they talk about the price twice", Offered(talk) == 0 && Offered(other) == 2);
		ModContent.GetInstance<HaggleHard>().Serve(talk, 0, out works);
		Say("R17", "a second try changes the price", !works && haggle.Percent(player, cooks[0]) == 90);

		roll.SetValue(null, (Func<float>)(() => 0.999f));
		int liked = favour.Of(player), full = Price(other);
		ModContent.GetInstance<HaggleHard>().Serve(other, 0, out works);
		Say("R18", $"pushing too hard costs nothing: {Price(other)} of {full}, favour {liked} to {favour.Of(player)}", !works && Price(other) > full * 1.1f && favour.Of(player) == liked - 2);
		roll.SetValue(null, before);

		var tag = new TagCompound();
		haggle.Save(tag);
		var again = new Haggle();
		again.Load(TagIO.Clone(tag));
		Say("R19", "what was agreed is lost by saving", again.Percent(player, cooks[0]) == 90 && again.Percent(player, cooks[1]) == 115);
		for (int i = 0; i < 1441; i++)
			haggle.UpdateSecond();
		Say("R19", "the price of yesterday still holds", haggle.Percent(player, cooks[0]) == 100 && haggle.Percent(player, cooks[1]) == 100 && Offered(talk) == 2);
		Atlas.Remove(place);
	}
}
