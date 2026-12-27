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
