using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using PlaceKit;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;

namespace BaseProbe;

public class BaseProbe : Mod { }

/// <summary>Has changed its name and twice what it saves.</summary>
public class Changed : PlaceData
{
	public int Minutes;

	public override int Version => 3;
	public override IEnumerable<string> FormerNames => new[] { "GoneMod/OldName" };

	public override void Upgrade(TagCompound tag, int from)
	{
		if (from == 1)
			tag["hours"] = tag.GetInt("days") * 24;
		else
			tag["minutes"] = tag.GetInt("hours") * 60;
	}

	public override void Save(TagCompound tag) => tag["minutes"] = Minutes;
	public override void Load(TagCompound tag) => Minutes = tag.GetInt("minutes");
}

public class TestSettings : Settings
{
	[System.ComponentModel.DefaultValue(5)]
	[Range(1, 100)]
	public int Limited;

	[System.ComponentModel.DefaultValue(60)]
	[Range(0, 10000)]
	[FormerSetting("Hours", Factor = 60)]
	public int Minutes;

	[FormerSetting("WasCalled")]
	public bool IsCalled;
}

public class Greed : Trait
{
	public override float Change(Resident who, Habit habit, float wish, int value) => habit.Name == Loved ? wish + 1000 : wish;

	public static string Loved = "";
}

public class Hamlet : Rank
{
	public override int Height => 1;
	public override int MostPeople => 20;
	public override bool Fits(Place place) => place.Key.StartsWith("many");
}

public class City : Rank
{
	public override int Height => 2;
	public override int MostPeople => 60;
	public static bool IsTime = true;
	public override PlaceKit.Events.Need When => PlaceKit.Events.Need.That(_ => IsTime);
	public override bool Fits(Place place) => place.Key.StartsWith("many");
	public override IReadOnlyDictionary<string, int> Needs { get; } = new Dictionary<string, int> { ["fountain"] = 1 };
}

/// <summary>Checks what later versions rely on: saves, settings, the numbers of residents, and many places at once.</summary>
public class Recorder : ModSystem
{
	private static readonly string folder = Environment.GetEnvironmentVariable("BASE");
	private static readonly List<string> lines = new();
	private int time;

	private static Atlas Atlas => ModContent.GetInstance<Atlas>();

	private static void Say(string number, string what, double value, double limit = 0, string unit = "") => lines.Add(string.Join("\t", number, what, value.ToString("0.#####", CultureInfo.InvariantCulture), limit.ToString(CultureInfo.InvariantCulture), unit));
	private static void Must(string number, string what, bool isRight) => Say(number, what, isRight ? 0 : 1);

	public override void PostUpdateEverything()
	{
		if (folder == null || ++time < 60)
			return;
		if (time == 60)
		{
			Try("saves", Saves);
			Try("settings", CheckSettings);
			Try("people", People);
			Try("ranks", Ranks);
			Try("realms", CheckRealms);
			Try("interface", Interface);
			Try("many", () => { Many(20); Many(200); });
			File.WriteAllLines(folder + "/report.new", lines);
			File.Move(folder + "/report.new", folder + "/report.txt", true);
		}
	}

	private static void Try(string what, Action check)
	{
		try
		{
			check();
		}
		catch (Exception problem)
		{
			Must("Y1", what + ": " + problem.ToString().Replace("\r", "").Replace("\n", " | "), false);
		}
	}

	private static byte[] Bytes(TagCompound tag)
	{
		using var memory = new MemoryStream();
		TagIO.ToStream(tag, memory, false);
		return memory.ToArray();
	}

	private static TagCompound Copy(TagCompound tag) => TagIO.FromStream(new MemoryStream(Bytes(tag)), false);

	private static TagCompound Again(TagCompound tag, bool touches = true)
	{
		Atlas.ClearWorld();
		Atlas.LoadWorldData(Copy(tag));
		foreach (Place place in Atlas.All)
		{
			foreach (PlaceData kind in ModContent.GetContent<PlaceData>())
			{
				if (touches)
					Get(place, kind);
			}
		}
		var saved = new TagCompound();
		Atlas.SaveWorldData(saved);
		return saved;
	}

	private static readonly MethodInfo get = typeof(Place).GetMethods(BindingFlags.NonPublic | BindingFlags.Instance).First(method => method.Name == "Get" && !method.IsGenericMethod);
	private static PlaceData Get(Place place, PlaceData kind) => (PlaceData)get.Invoke(place, new object[] { kind });

	private static IEnumerable<TagCompound> PeopleOf(TagCompound world) => world.GetList<TagCompound>("places").SelectMany(place => place.GetCompound("data").GetCompound("PlaceKit/Population").GetList<TagCompound>("people"));
	private static IEnumerable<TagCompound> OrdersOf(TagCompound world) => world.GetList<TagCompound>("places").SelectMany(place => place.GetCompound("data").GetCompound("PlaceKit/Board").GetList<TagCompound>("orders"));

	private static void Saves()
	{
		var keys = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string path in Directory.GetFiles(folder, "*.nbt").Order())
		{
			string name = Path.GetFileNameWithoutExtension(path);
			TagCompound old = TagIO.FromFile(path), now = Again(old), twice = Again(now);
			lines.Add($"info\t{name}\t{old.GetList<TagCompound>("places").Count} places, {PeopleOf(old).Count()} people, {OrdersOf(old).Count()} orders");
			Must("Y5", $"{name}: places are lost", Atlas.All.Count == old.GetList<TagCompound>("places").Count);
			Must("Y5", $"{name}: people are lost or changed", PeopleOf(old).Select(Who).SequenceEqual(PeopleOf(now).Select(Who)));
			Must("Y5", $"{name}: orders are lost", OrdersOf(old).Select(order => order.GetString("kind")).Order().SequenceEqual(OrdersOf(now).Select(order => order.GetString("kind")).Order()));
			Must("Y5", $"{name}: saving it again changes it", Bytes(now).SequenceEqual(Bytes(twice)));
			string[] gone = old.GetList<TagCompound>("places").SelectMany(place => place.GetCompound("data").Select(data => place.GetString("key") + " " + data.Key)).Except(now.GetList<TagCompound>("places").SelectMany(place => place.GetCompound("data").Select(data => place.GetString("key") + " " + data.Key))).ToArray();
			Must("Y5", $"{name}: data is lost: {string.Join(", ", gone)}", gone.Length == 0);
			Must("Y1", $"{name}: somebody lives in a bed that is not there, or two have the same number", Atlas.All.All(place => place.Get<Population>().All.Select(who => who.Id).Distinct().Count() == place.Get<Population>().All.Count && place.Get<Population>().All.All(who => who.Bed < place.SpotsOf("bed").Count())));
			Collect(now, "", keys);
		}
		File.WriteAllLines(folder + "/keys.txt", keys);

		// A newer version has saved the people.
		TagCompound deep = TagIO.FromFile(Directory.GetFiles(folder, "*deep.nbt").First());
		TagCompound people = deep.GetList<TagCompound>("places").Select(place => place.GetCompound("data").GetCompound("PlaceKit/Population")).First(one => one.Count > 0);
		(people["version"], people["future"]) = (99, "something");
		int before = PeopleOf(deep).Count();
		TagCompound kept = Again(deep);
		Must("Y1", "what a newer version has saved is changed", PeopleOf(kept).Count() == before && Bytes(kept).AsSpan().IndexOf("something"u8) >= 0);
		deep["format"] = 99;
		Must("Y1", "a whole world of a newer version is changed", Bytes(Again(deep)).SequenceEqual(Bytes(deep)));

		// Renamed and changed twice.
		var data = new TagCompound { ["GoneMod/OldName"] = new TagCompound { ["days"] = 2 } };
		var renamed = new TagCompound { ["places"] = new List<TagCompound> { new() { ["key"] = "test/renamed", ["area"] = new Rectangle(100, 100, 50, 50), ["state"] = "", ["data"] = data } } };
		TagCompound renewed = Again(renamed);
		Must("Y1", "data with a former name or an old version is not found", Atlas.Find("test/renamed").Get<Changed>().Minutes == 2 * 24 * 60);
		TagCompound saved = renewed.GetList<TagCompound>("places")[0].GetCompound("data");
		Must("Y1", "the former name is saved again", !saved.ContainsKey("GoneMod/OldName") && saved.GetCompound("BaseProbe/Changed").GetInt("version") == 3);

		// An order of a mod that is gone.
		var lost = new TagCompound { ["kind"] = "GoneMod/Dig", ["age"] = 3, ["for"] = 0, ["deep"] = 12 };
		renamed.GetList<TagCompound>("places")[0].GetCompound("data")["PlaceKit/Board"] = new TagCompound { ["orders"] = new List<TagCompound> { lost } };
		TagCompound order = OrdersOf(Again(Again(renamed))).FirstOrDefault();
		Must("Y1", "an order of a missing mod is lost", order?.GetInt("deep") == 12);

		Must("Y3", "an address does not survive being written down", Address.Parse(new Address("WorldTravel/Fishing", "WorldTravel/Coast").ToString()) == new Address("WorldTravel/Fishing", "WorldTravel/Coast") && Address.Parse("a/b") == new Address("a/b"));
		Atlas.ClearWorld();
	}

	private static string Who(TagCompound who) => string.Join(",", who.GetInt("id"), who.GetString("name"), who.GetInt("seed"), who.GetInt("bed"), who.GetString("job"), who.GetString("temper"), who.GetInt("coins"), who.GetInt("owes"), who.GetInt("practice"), who.GetList<TagCompound>("bag").Count);

	/// <summary>The keys that are used in a save. What stands below "tiles", "data" of items and so on belongs to the game.</summary>
	private static void Collect(TagCompound tag, string path, ISet<string> keys)
	{
		foreach ((string key, object value) in tag)
		{
			string here = path + "/" + key;
			if (path.EndsWith("/data") && !(key.StartsWith("PlaceKit/")))
				continue;
			keys.Add(here);
			if (key is "bag" or "item" or "stats" or "part")
				continue;
			if (value is TagCompound inner)
				Collect(inner, here, keys);
			else if (value is System.Collections.IEnumerable many and not string)
			{
				foreach (TagCompound one in many.OfType<TagCompound>())
					Collect(one, here, keys);
			}
		}
	}

	private static void CheckSettings()
	{
		var settings = new TestSettings();
		JsonConvert.PopulateObject("{ \"Limited\": 5000, \"Hours\": 3, \"WasCalled\": true, \"Nonsense\": 1 }", settings);
		Must("Y7", "a number out of range is not corrected", settings.Limited == 100);
		Must("Y7", "a renamed setting with another unit is not found", settings.Minutes == 180);
		Must("Y7", "a renamed setting is not found", settings.IsCalled);
		Must("Y7", "unknown settings are written again", !JsonConvert.SerializeObject(settings).Contains("Nonsense"));
	}

	private static Place Village(int i, bool hasChest = true)
	{
		int x = 300 + i % 40 * 90, y = 200 + i / 40 * 90;
		var place = new Place("many/" + i) { Name = "Many " + i, Area = new Rectangle(x, y, 80, 50), Tags = { "village" } };
		foreach (string kind in new[] { "square", "store", "table", "kitchen", "entrance", "mine", "field" })
			place.Spots.Add(new Spot(kind, new Point(x + 10, y + 40)));
		for (int bed = 0; bed < 20; bed++)
			place.Spots.Add(new Spot("bed", new Point(x + bed * 3, y + 40)));
		Atlas.Add(place);
		Job[] jobs = ModContent.GetContent<Job>().ToArray();
		for (int k = 0; k < 20; k++)
			place.Get<Population>().Add(jobs[(i + k * 7) % jobs.Length], null, null, i * 100 + k);
		// Everybody has a real chest.
		for (int dx = 10; dx < 12; dx++)
		{
			for (int dy = 38; dy < 41; dy++)
			{
				Main.tile[x + dx, y + dy].ClearEverything();
				if (dy == 40)
					WorldGen.PlaceTile(x + dx, y + dy, TileID.Stone, true, true);
			}
		}
		if (hasChest)
			WorldGen.PlaceChest(x + 10, y + 39);
		var store = place.Get<Storehouse>();
		for (int k = 0; k < 25; k++)
			store.Put(ItemID.Wood + k, 20 + (i * 13 + k * 31) % 80);
		store.Put(ItemID.CookedFish, 99);
		return place;
	}

	private static void People()
	{
		Place place = Village(0);
		Persona[] all = place.Get<Population>().All.ToArray();
		Must("Y1", "a new resident does not begin with the life and mana of a player", all.All(who => who.Get<MaxLife>() == 100 && who.Get<MaxMana>() == 20));
		PropertyInfo age = typeof(Persona).GetProperty(nameof(Persona.Age));
		foreach (Persona who in all)
			age.SetValue(who, 1440 * 100);
		int[] old = all.Select(who => who.Get<MaxLife>()).ToArray();
		lines.Add($"info\tlargest life after 100 quiet days\t{old.Min()} to {old.Max()}, {old.Distinct().Count()} different");
		Must("Y1", "everybody has the same limit, or grows beyond it by time alone", old.Distinct().Count() > 5 && old.All(life => life is >= 100 and <= 300));
		all[0].Learn(50);
		Must("Y1", "experience does not lead beyond the limit", all[0].Get<MaxLife>() == old[0] + 10);
		all[0].Learn(1_000_000);
		Must("Y1", "somebody gets stronger than a player", all[0].Get<MaxLife>() == 500 && all[0].Get<MaxMana>() == 200);
		int[] greed = all.Select(who => who.Get<Greed>()).ToArray();
		all[1].Add<Greed>(7);
		var helmet = new Item(ItemID.IronHelmet);
		bool wears = all[2].Outfit.TryWear(helmet, out _) && all[2].Outfit.TryWear(new Item(ItemID.HermesBoots), out _) && !all[2].Outfit.TryWear(new Item(ItemID.HermesBoots), out _);
		wears &= all[2].Outfit.TryWear(new Item(ItemID.MoltenHelmet), out Item before) && before?.type == ItemID.IronHelmet && !all[2].Outfit.TryWear(new Item(ItemID.IronHelmet), out _);
		Must("Y1", "somebody does not put on what is better, or wears something twice", wears && all[2].Outfit.Defense == new Item(ItemID.MoltenHelmet).defense);
		string plain = HabitOf(place, all[4]);
		Greed.Loved = nameof(Stroll); // What people do when there is nothing to do.
		Must("Y9", "a trait of another mod does not change what somebody does", plain != Greed.Loved && HabitOf(place, all[4]) == Greed.Loved);
		Greed.Loved = "";
		var saved = new TagCompound();
		Atlas.SaveWorldData(saved);
		Again(saved);
		Persona[] again = Atlas.Find("many/0").Get<Population>().All.ToArray();
		Must("Y1", "numbers, experience or clothes are lost", again[0].Get<MaxLife>() == 500 && again[1].Get<Greed>() == Math.Min(100, greed[1] + 7) && again[2].Outfit.Defense == all[2].Outfit.Defense && again[3].Get<Greed>() == greed[3] && again[3].Age == 144000);
		Atlas.ClearWorld();
	}

	/// <summary>What somebody with a body does now.</summary>
	private static string HabitOf(Place place, Persona who)
	{
		who.Energy = 5; // Tired: they want to sit down.
		typeof(Resident).GetMethod("Appear", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { place, who, null });
		NPC npc = place.Get<Population>().BodyOf(who);
		string habit = ((Resident)npc.ModNPC).Habit?.Name;
		npc.active = false;
		return habit;
	}

	/// <summary>Everything that other mods may use.</summary>
	private static void Interface()
	{
		foreach (Mod mod in ModLoader.Mods.Where(mod => mod.Name.EndsWith("Kit")))
		{
			const BindingFlags own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
			var all = new SortedSet<string>(StringComparer.Ordinal);
			foreach (Type type in mod.Code.GetExportedTypes())
			{
				all.Add($"{Name(type)} : {Name(type.BaseType)} in {type.Namespace}");
				foreach (MethodBase method in type.GetMethods(own).Cast<MethodBase>().Concat(type.GetConstructors(own)))
				{
					if ((method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly) && !method.Name.Contains('<') && method.Name is not (".cctor" or "GetHashCode" or "Equals" or "ToString" or "PrintMembers"))
						all.Add($"{Name(type)}.{method.Name}({string.Join(", ", method.GetParameters().Select(one => Name(one.ParameterType)))}) {Name((method as MethodInfo)?.ReturnType)}{(method.IsAbstract ? " abstract" : "")}");
				}
				foreach (FieldInfo field in type.GetFields(own).Where(field => field.IsPublic || field.IsFamily))
					all.Add($"{Name(type)}.{field.Name} {Name(field.FieldType)}");
			}
			File.WriteAllLines($"{folder}/api-{mod.Name}.txt", all);
			Must("Y15", $"{mod.Name} is compiled without optimization", mod.Code.GetCustomAttribute<DebuggableAttribute>() is not { IsJITOptimizerDisabled: true });
		}
	}

	private static string Name(Type type)
	{
		if (type == null)
			return "-";
		string name = (type.IsNested && !type.IsGenericParameter ? Name(type.DeclaringType) + "+" : "") + type.Name;
		return type.IsGenericType ? $"{name}<{string.Join(",", type.GetGenericArguments().Select(Name))}>" : name;
	}

	private static void Ranks()
	{
		foreach (Place old in Atlas.All.ToList())
			Atlas.Remove(old);
		Place place = Village(0);
		var standing = place.Get<Standing>();
		Must("I2", "a place without a rank has a limit of its own", standing.Rank == null && standing.MostPeople == PlaceKitConfig.Rules.MostPeople);
		standing.Rank = ModContent.GetInstance<Hamlet>();
		Rank next = standing.Rank.Above(place);
		Must("I1", "the next rank is wrong", next is City);
		Must("I4", "a place rises although something is missing", !standing.TryRise() && standing.Lacks(next).ContainsKey("fountain"));
		place.Spots.Add(new Spot("fountain", place.Spots[0].Tile));
		while (place.Get<Population>().All.Count < 20)
			place.Get<Population>().Add(ModContent.GetInstance<Resting>());
		place.Get<Storehouse>().Put(Terraria.ID.ItemID.CookedFish, 200);
		City.IsTime = false;
		Must("GA4", "a place rises before the world is ready for it", !standing.TryRise() && standing.Lacks(next).Keys.SequenceEqual(new[] { "world" }));
		City.IsTime = true;
		Must("I4", "a full place with everything does not rise: " + string.Join(", ", standing.Lacks(next)), standing.TryRise() && standing.Rank is City && standing.MostPeople == 60);
		Must("I4", "it rises beyond the highest rank", !standing.TryRise());
		var tag = new TagCompound();
		standing.Save(tag);
		var far = new TagCompound();
		standing.SendFar(far);
		standing.Load(new TagCompound());
		Must("I1", "the rank does not reach players far away", standing.Rank == null && Heard(standing, far) is City);
		standing.Load(Copy(tag));
		Must("I1", "the rank is not saved", standing.Rank is City);
		standing.Load(new TagCompound { ["rank"] = "Gone/Castle" });
		var again = new TagCompound();
		standing.Save(again);
		Must("Y1", "the rank of a missing mod is lost", again.GetString("rank") == "Gone/Castle");
	}

	private static Rank Heard(Standing standing, TagCompound far)
	{
		standing.LoadFar(Copy(far));
		return standing.Rank;
	}

	private static void CheckRealms()
	{
		foreach (Place old in Atlas.All.ToList())
			Atlas.Remove(old);
		Place[] three = Enumerable.Range(0, 3).Select(i => Village(i)).ToArray();
		Realm north = RealmAtlas.Found("north", "North", Color.Blue, three[0]);
		RealmAtlas.Join(north, three[1]);
		Realm south = RealmAtlas.Found("south", "South", Color.Red, three[2]);
		Must("I3", "the members are wrong", north.Members.Count == 2 && RealmAtlas.Of(three[1]) == north && RealmAtlas.Of(three[2]) == south && RealmAtlas.AreTogether(three[0], three[1]) && !RealmAtlas.AreTogether(three[1], three[2]));
		three[0].Get<Relations>().Declare(Side.Of(three[1]), true);
		three[0].Get<Relations>().Declare(Side.Of(three[2]), true);
		Must("I14", "members of one realm fight", !Side.AreEnemies(Side.Of(three[0]), Side.Of(three[1])) && Side.AreEnemies(Side.Of(three[0]), Side.Of(three[2])));
		var atlas = ModContent.GetInstance<RealmAtlas>();
		var tag = new TagCompound();
		atlas.SaveWorldData(tag);
		atlas.ClearWorld();
		atlas.LoadWorldData(Copy(tag));
		north = RealmAtlas.Find("north");
		Must("I3", "a realm is not saved", north is { Members.Count: 2, Name: "North" } && north.Color == Color.Blue && north.Capital == three[0].Address);
		Atlas.Remove(three[0]);
		Must("I3", "nobody follows when the capital is gone", north.Members.Count == 1 && north.Capital == three[1].Address);
		RealmAtlas.Join(RealmAtlas.Find("south"), three[1]);
		Must("I3", "a realm without members goes on", RealmAtlas.Find("north") == null && RealmAtlas.Of(three[1])?.Key == "south");
		var newer = new TagCompound { ["format"] = 99, ["later"] = "kept" };
		atlas.ClearWorld();
		atlas.LoadWorldData(newer);
		tag = new TagCompound();
		atlas.SaveWorldData(tag);
		Must("Y1", "realms of a newer version are lost", tag.GetString("later") == "kept");
		atlas.ClearWorld();
	}

	private static void Many(int count)
	{
		foreach (Place old in Atlas.All.ToList())
			Atlas.Remove(old);
		for (int i = 0; i < count; i++)
			Village(i, i % 4 != 3); // Some have lost theirs.
		var first = new Dictionary<string, double>();
		for (int warm = 0; warm < 45; warm++)
		{
			foreach (Place place in Atlas.All)
			{
				foreach (PlaceData kind in ModContent.GetContent<PlaceData>())
				{
					PlaceData data = Get(place, kind);
					long start = Stopwatch.GetTimestamp();
					data.UpdateSecond();
					first[kind.Name] = Math.Max(first.GetValueOrDefault(kind.Name), Stopwatch.GetElapsedTime(start).TotalMilliseconds);
				}
			}
		}
		lines.Add($"info\t{count} places, longest in the first 45 s\t{string.Join(", ", first.Where(one => one.Value > 0.7).OrderByDescending(one => one.Value).Select(one => $"{one.Key} {one.Value:0.0} ms"))}");
		GC.Collect();
		var sums = new List<double>();
		var worst = new List<double>();
		for (int second = 0; second < 90; second++)
		{
			(double sum, double longest) = (0, 0);
			foreach (Place place in Atlas.All)
			{
				long start = Stopwatch.GetTimestamp();
				Atlas.UpdateSecond(place);
				double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
				(sum, longest) = (sum + time, Math.Max(longest, time));
			}
			sums.Add(sum);
			worst.Add(longest);
		}
		sums.Sort();
		worst.Sort();
		lines.Add($"info\t{count} places, longest single one\t{worst[^1]:0.00} ms, usually {worst[45]:0.00} ms");
		foreach (PlaceData kind in ModContent.GetContent<PlaceData>())
		{
			(double all, double longest) = (0, 0);
			for (int second = 0; second < 45; second++)
			{
				foreach (Place place in Atlas.All)
				{
					PlaceData data = Get(place, kind);
					long start = Stopwatch.GetTimestamp();
					data.UpdateSecond();
					double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
					(all, longest) = (all + time, Math.Max(longest, time));
				}
			}
			if (longest > 0.5 || all / 45 > 0.5)
				lines.Add($"info\t   {kind.Name}\t{all / 45:0.00} ms for all, longest {longest:0.00} ms");
		}
		if (count == 200)
		{
			Say("Y13", "200 places with 4000 people far away, time per update", sums[45] / 60, 0.2, "ms");
			// The two longest may be a break of the computer or the memory being cleaned.
			Say("Y11", "200 places, longest single step", worst[^3], 2, "ms");
			(string one, string other) = (Side.Of(Atlas.All[^1]), Side.Of(Atlas.All[^2]));
			long start = Stopwatch.GetTimestamp();
			for (int i = 0; i < 50_000; i++)
				Side.AreEnemies(one, other);
			Say("Y12", "200 places, asking whether two are enemies", Stopwatch.GetElapsedTime(start).TotalMicroseconds / 50_000, 1, "us");
		}
	}
}
