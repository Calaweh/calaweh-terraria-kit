using System.Linq;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.Localization;

namespace PlaceKit.People;

public class AskWork : Topic
{
	public override float Order => 1;
	public override string Answer(Talk talk) => talk.Fill(talk.Job.About);
}

public class AskPlace : Topic
{
	public override float Order => 2;
}

/// <summary>Tells about somebody else who lives here.</summary>
public class AskPeople : Topic
{
	private LocalizedText About => Text("About", () => "{0} {1}");

	public override float Order => 3;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Place.Get<Population>().All.Count > 1;

	public override string Answer(Talk talk)
	{
		Persona[] others = talk.Place.Get<Population>().All.Where(persona => persona != talk.Persona).ToArray();
		Persona other = Main.rand.Next(others);
		return About.Format(other.DisplayName, other.Job.DisplayName, other.Temper.DisplayName);
	}

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		_ = About;
	}
}

public class Fight : Topic
{
	public override TopicGroup Group => TopicGroup.Peace;
	public override float Order => 90;
	public override LocalizedText Question => Text(nameof(Question), () => "?");
	public override bool Fits(Talk talk) => !talk.IsAtWar && PlaceKitConfig.Rules.PlayersMayAttack;

	public override string Answer(Talk talk)
	{
		War.Ask(talk.Place);
		return base.Answer(talk);
	}
}

public class Apologize : Topic
{
	private LocalizedText TooPoor => Text(nameof(TooPoor), () => "...");

	public override TopicGroup Group => TopicGroup.Peace;
	public override float Order => 0;
	public override LocalizedText Question => Text(nameof(Question), () => "?").WithFormatArgs(Main.ValueToCoins(War.Price));
	public override bool Fits(Talk talk) => talk.IsAtWar || talk.IsAngry;
	public override string Answer(Talk talk) => War.Apologize(talk.Place) ? base.Answer(talk) : TooPoor.Value;

	public override void SetStaticDefaults() => (_, _, _) = (Title, TooPoor, Text(nameof(Question), () => "?"));
}

// What everybody can say. Content mods add more, for a job, a place or an event.

public class FirstMeeting : Remark
{
	public override float Weight(Talk talk) => talk.TimesMet == 0 ? 20 : 0;
}

public class Known : Remark
{
	public override float Weight(Talk talk) => talk.TimesMet is > 0 and < 5 ? 2 : 0;
}

public class OldFriend : Remark
{
	public override float Weight(Talk talk) => talk.TimesMet >= 5 ? 3 : 0;
}

public class GoodMorning : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.TimesMet > 0 && talk.Hour is > 5 and < 10 ? 2 : 0;
}

public class LateAtNight : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Hour is > 21.5f or < 5 ? 8 : 0;
}

public class InTheRain : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.IsRaining && talk.TimesMet > 0 ? 4 : 0;
}

public class InDanger : Remark
{
	public override float Weight(Talk talk) => talk.Place.State.IsDangerous && !talk.IsAtWar ? 200 : 0;
}

public class AfterDanger : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Place.State is Rebuilding && !talk.IsAngry ? 40 : 0;
}

public class Angry : Remark
{
	public override float Weight(Talk talk) => talk.IsAngry ? 10_000 : 0;
}

public class AtWar : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.IsAtWar ? 10_000 : 0;
}

public class PlaceIsNice : Remark
{
	public override string Topic => nameof(AskPlace);
}

public class PlaceIsUnsafe : Remark
{
	public override string Topic => nameof(AskPlace);
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Place.State.IsNormal ? 0 : 20;
}

public class FightAnswer : Remark
{
	public override string Topic => nameof(Fight);
	public override int Lines => 2;
}

public class ApologyAnswer : Remark
{
	public override string Topic => nameof(Apologize);
	public override int Lines => 2;
}

public class SmallTalk : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 8;
	public override float Weight(Talk talk) => talk.Place.State.IsDangerous ? 0 : 1;
}

public class RainTalk : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.IsRaining && !talk.Place.State.IsDangerous ? 2 : 0;
}

public class Help : Remark
{
	public override string Topic => "Bubble";
	public override float Weight(Talk talk) => talk.Place.State.IsDangerous ? 1 : 0;
}

public class Careful : Remark
{
	public override string Topic => "Startled";
}

public class Hungry : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Persona.Trouble.HasFlag(Trouble.Hungry) ? 6 : 0;
}

public class Tired : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Persona.Trouble.HasFlag(Trouble.Tired) ? 6 : 0;
}

public class NeedMaterial : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Persona.Trouble.HasFlag(Trouble.NoMaterial) ? 5 : 0;
}
