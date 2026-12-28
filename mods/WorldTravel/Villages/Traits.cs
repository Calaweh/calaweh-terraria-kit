using System;
using PlaceKit.Orders;
using PlaceKit.People;

namespace WorldTravel.Villages;

/// <summary>How much somebody wants to own. They work rather than talk, and as a mayor they want higher taxes.</summary>
public class Desire : Trait
{
	private const float Middle = 50, WorkMore = 4, TaxMore = 8;

	public override float Change(Resident who, Habit habit, float wish, int value) => habit switch
	{
		Work or Labour when wish < 50 => wish + (value - Middle) / Middle * WorkMore,
		_ => wish,
	};

	public override int ChangeTax(int rate, int value) => value > 70 ? rate + (int)((value - 70) / 30f * TaxMore) : value < 30 ? rate - (int)((30 - value) / 30f * TaxMore) : rate;

	/// <summary>From a third cheaper to a third dearer.</summary>
	public override float ChangePrice(float price, int value) => price * (1 + (value - Middle) / Middle / 3);
}

/// <summary>How little somebody minds hurting others. The worst of them rob players who show their money, above all those who were given armour.</summary>
public class Malice : Trait
{
	private const int Begins = 75, Protected = 6; // Of 100; defense of what they wear.
	private const float Highest = 0.04f, Armoured = 2.5f, Quarrelsome = 0.25f;

	/// <summary>A bad mayor picks a quarrel every few days.</summary>
	public override float Quarrels(int value) => value < Begins ? 0 : (value - Begins + 1f) / (101 - Begins) * Quarrelsome;

	public override float Robs(Persona who, int value)
	{
		if (value < Begins || who.Temper.IsTimid)
			return 0;
		float urge = (value - Begins + 1f) / (100 - Begins) * Highest;
		urge *= 0.5f + who.Get<Desire>() / 100f;
		return MathF.Min(0.2f, who.Outfit.Defense >= Protected ? urge * Armoured : urge);
	}
}
