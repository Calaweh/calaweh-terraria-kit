using System;
using System.Linq;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;

namespace PlaceKit.Events;

/// <summary>
/// Something that has to be true before an event begins, or while a part of it goes on. They are put together like words:
/// <code>Need.Tag("village") &amp; Need.Spot("square") &amp; !Need.Rain</code>
/// Everything else is a function: <c>Need.That(place => …)</c>.
/// </summary>
public sealed class Need
{
	private readonly Func<Place, bool> test;

	private Need(Func<Place, bool> test) => this.test = test;

	public bool IsTrue(Place place) => test(place);

	public static Need That(Func<Place, bool> test) => new(test);

	public static readonly Need Day = new(_ => Main.dayTime), Night = !Day, Rain = new(_ => Main.raining), HardMode = new(_ => Main.hardMode);

	public static Need Tag(string tag) => new(place => place.Is(tag));
	public static Need Only(string key) => new(place => place.Key == key);
	public static Need Spot(string kind) => new(place => place.SpotsOf(kind).Any());
	public static Need People(int least) => new(place => place.Get<Population>().All.Count >= least);
	public static Need State<T>() where T : PlaceState => new(place => place.State is T);

	/// <summary>True with this chance, each time it is asked.</summary>
	public static Need Chance(float chance) => new(_ => Main.rand.NextFloat() < chance);

	public static Need operator &(Need a, Need b) => new(place => a.test(place) && b.test(place));
	public static Need operator |(Need a, Need b) => new(place => a.test(place) || b.test(place));
	public static Need operator !(Need a) => new(place => !a.test(place));
}
