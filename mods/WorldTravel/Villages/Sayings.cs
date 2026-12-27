using PlaceKit.People;

namespace WorldTravel.Villages;

/// <summary>A greeting from people of one job.</summary>
public abstract class JobTalk<TJob> : Remark where TJob : Job
{
	public override int Lines => 4;
	public override float Weight(Talk talk) => talk.Job is TJob ? 2 : 0;
}

/// <summary>Something people of one job say to each other.</summary>
public abstract class JobBubble<TJob> : Remark where TJob : Job
{
	public override string Topic => "Bubble";
	public override int Lines => 3;
	public override float Weight(Talk talk) => talk.Job is TJob ? 2 : 0;
}

/// <summary>What people say about the village they live in. One for each tag a village may have.</summary>
public abstract class VillageTalk : Remark
{
	public abstract string Tag { get; }

	public override int Lines => 4;

	public override float Weight(Talk talk) => talk.Place.Is(Tag) ? 2 : 0;
}

public class FisherTalk : JobTalk<Fisher> { }
public class FisherBubble : JobBubble<Fisher> { }

public class NetMakerTalk : JobTalk<NetMaker> { }
public class NetMakerBubble : JobBubble<NetMaker> { }

public class BoatBuilderTalk : JobTalk<BoatBuilder> { }
public class BoatBuilderBubble : JobBubble<BoatBuilder> { }

public class FarmerTalk : JobTalk<Farmer> { }
public class FarmerBubble : JobBubble<Farmer> { }

public class MillerTalk : JobTalk<Miller> { }
public class MillerBubble : JobBubble<Miller> { }

public class BeekeeperTalk : JobTalk<Beekeeper> { }
public class BeekeeperBubble : JobBubble<Beekeeper> { }

public class MinerTalk : JobTalk<Miner> { }
public class MinerBubble : JobBubble<Miner> { }

public class SmithTalk : JobTalk<Smith> { }
public class SmithBubble : JobBubble<Smith> { }

public class ShepherdTalk : JobTalk<Shepherd> { }
public class ShepherdBubble : JobBubble<Shepherd> { }

public class WoodcutterTalk : JobTalk<Woodcutter> { }
public class WoodcutterBubble : JobBubble<Woodcutter> { }

public class HerbalistTalk : JobTalk<Herbalist> { }
public class HerbalistBubble : JobBubble<Herbalist> { }

public class HunterTalk : JobTalk<Hunter> { }
public class HunterBubble : JobBubble<Hunter> { }

public class BakerTalk : JobTalk<Baker> { }
public class BakerBubble : JobBubble<Baker> { }

public class WeaverTalk : JobTalk<Weaver> { }
public class WeaverBubble : JobBubble<Weaver> { }

public class GuardTalk : JobTalk<Guard> { }
public class GuardBubble : JobBubble<Guard> { }

public class ScholarTalk : JobTalk<Scholar> { }
public class ScholarBubble : JobBubble<Scholar> { }

/// <summary>What a guard shouts while fighting. Weight is 0 unless a guard is defending.</summary>
public class GuardFight : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 4;
	public override float Weight(Talk talk) => talk.Job is Guard && talk.Resident.Habit is Defend ? 4 : 0;
}

/// <summary>What anyone else shouts while fighting back, whatever their job. Weight is 0 unless they are defending.</summary>
public class VillagerFight : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 6;
	public override float Weight(Talk talk) => talk.Resident.Habit is Defend && talk.Job is not (Guard or Hunter) ? 4 : 0;
}

/// <summary>What a hunter shouts while shooting a bow. Weight is 0 unless a hunter is defending.</summary>
public class HunterShot : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 3;
	public override float Weight(Talk talk) => talk.Job is Hunter && talk.Resident.Habit is Defend ? 4 : 0;
}

/// <summary>What people say while they hide at home. Weight is 0 unless they are hiding.</summary>
public class Hiding : Remark
{
	public override string Topic => "Bubble";
	public override int Lines => 3;
	public override float Weight(Talk talk) => talk.Resident.Habit is Hide ? 4 : 0;
}

public class FishingVillage : VillageTalk
{
	public override string Tag => "fishing";
}

public class FarmVillage : VillageTalk
{
	public override string Tag => "farming";
}

public class MountainVillage : VillageTalk
{
	public override string Tag => "mountain";
}

public class ForestVillage : VillageTalk
{
	public override string Tag => "forest";
}

public class MarketVillage : VillageTalk
{
	public override string Tag => "market";
}
