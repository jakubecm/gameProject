using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdShutdown.Core
{
    /// <summary>What a rack is, as far as the case is concerned. The player never sees this, only the readings it causes.</summary>
    public enum RackKind
    {
        Normal = 0,

        /// <summary>A rack in the hot aisle of the relay node: warm, running, network traffic only.</summary>
        Relay = 1,

        /// <summary>A rack in the rogue aisle that is hot only because its fans failed.</summary>
        Decoy = 2,

        /// <summary>The rack running the AI.</summary>
        Rogue = 3,
    }

    public enum RackFans
    {
        Running = 0,
        Stopped = 1,

        /// <summary>Running hard and loud (every accelerator at full load).</summary>
        Loud = 2,
    }

    public enum RackLoad
    {
        Mixed = 0,
        NetworkOnly = 1,
        Low = 2,
        FullAccelerators = 3,
    }

    /// <summary>What the player reads at a rack (docs/core-loop.md, the prototype readout).</summary>
    public readonly struct RackReading
    {
        public RackReading(RackKind kind, float temperatureCelsius, RackFans fans, RackLoad load)
        {
            Kind = kind;
            TemperatureCelsius = temperatureCelsius;
            Fans = fans;
            Load = load;
        }

        public RackKind Kind { get; }

        public float TemperatureCelsius { get; }

        public RackFans Fans { get; }

        public RackLoad Load { get; }
    }

    /// <summary>
    /// One run's case: which rack runs the AI and everything the clues and readings are derived from. Made from the
    /// seed and the hall's node codes only (System.Random), so the same seed and hall always give the same case.
    ///
    /// The relay node always lies in a different hall row than the rogue node. The hall-row clue (the rogue node's
    /// row) and the power clue (the rogue node and the relay node) therefore meet in exactly one node.
    /// </summary>
    public sealed class RunCase
    {
        private readonly HashSet<RackId> decoys;
        private readonly HashSet<RackId> openable;
        private readonly Dictionary<HallNode, float> feederAmps;
        private readonly Dictionary<AisleId, float> returnLine;

        private RunCase(
            int seed, RunTuning tuning, IReadOnlyList<HallNode> nodes, RackId rogueRack, HallNode relayNode, HallAisle relayAisle,
            IReadOnlyList<RackId> decoyRacks, HallNode powerFirst, HallNode powerSecond, Dictionary<HallNode, float> feederAmps,
            HashSet<RackId> openable, AisleId hotFirst, AisleId hotSecond, Dictionary<AisleId, float> returnLine, IReadOnlyList<AisleId> aisles)
        {
            this.openable = openable;
            HotAisleFirst = hotFirst;
            HotAisleSecond = hotSecond;
            this.returnLine = returnLine;
            Aisles = aisles;
            Seed = seed;
            Tuning = tuning;
            Nodes = nodes;
            RogueRack = rogueRack;
            RelayNode = relayNode;
            RelayAisle = relayAisle;
            Decoys = decoyRacks;
            PowerFirst = powerFirst;
            PowerSecond = powerSecond;
            this.feederAmps = feederAmps;
            decoys = new HashSet<RackId>(decoyRacks);
            Wiring = FeederWiring.Create(nodes, seed);
            StreamRhythm = BurstRhythm.Random(new Random(StableHash.Combine(seed, RhythmStream)));
        }

        public int Seed { get; }

        public RunTuning Tuning { get; }

        /// <summary>The hall's nodes in the order they were given.</summary>
        public IReadOnlyList<HallNode> Nodes { get; }

        public RackId RogueRack { get; }

        public HallNode RogueNode => RogueRack.Node;

        public HallAisle RogueAisle => RogueRack.Aisle;

        /// <summary>The node the AI uses to move data: high power draw, one hot aisle, no rogue rack.</summary>
        public HallNode RelayNode { get; }

        public HallAisle RelayAisle { get; }

        /// <summary>One or two racks in the rogue aisle, never the rogue rack.</summary>
        public IReadOnlyList<RackId> Decoys { get; }

        /// <summary>The two nodes the power room shows as high, in the (random) order the clue gives them.</summary>
        public HallNode PowerFirst { get; }

        public HallNode PowerSecond { get; }

        /// <summary>The aisle of the rogue rack.</summary>
        public AisleId RogueAisleId => RogueRack.AisleId;

        /// <summary>The two hot aisles (the rogue aisle and the relay node's hot aisle) in the (random) order the clue gives them.</summary>
        public AisleId HotAisleFirst { get; }

        public AisleId HotAisleSecond { get; }

        /// <summary>Every aisle of the hall: the nodes in the order given, north then south.</summary>
        public IReadOnlyList<AisleId> Aisles { get; }

        /// <summary>True when the aisle's return line reads in the hot band: the rogue aisle and the relay node's hot aisle.</summary>
        public bool IsHotAisle(AisleId aisle) => aisle == HotAisleFirst || aisle == HotAisleSecond;

        /// <summary>
        /// The temperature of an aisle's return line in degrees Celsius (what the cooling plant's gauges show) when the copy is
        /// <paramref name="progress"/> done. A hot line climbs with it (<see cref="RunTuning.ReturnLineCreep"/>), never out of the hot band;
        /// a normal one stays as it is.
        /// </summary>
        public float GetReturnLineTemperature(AisleId aisle, float progress = 0f)
        {
            if (!returnLine.TryGetValue(aisle, out float temperature)) throw new ArgumentException($"{aisle} is not an aisle of this hall.", nameof(aisle));
            if (!IsHotAisle(aisle) || progress <= 0f) return temperature;

            var band = Tuning.HotReturnLineTemperature;
            return Round(temperature + (band.Max - temperature) * Tuning.ReturnLineCreep * Math.Min(1f, progress), band);
        }

        /// <summary>
        /// The racks whose door can be opened: the rogue rack, the decoys, the relay node's hot racks and a few random others
        /// (<see cref="RunTuning.ExtraOpenableRacks"/>). A door that opens tells nothing by itself. Never an end rack of a row.
        /// </summary>
        public IReadOnlyCollection<RackId> OpenableRacks => openable;

        public bool IsOpenable(RackId rack) => openable.Contains(rack);

        /// <summary>
        /// The first and the last rack of each row (numbers 1, 14, 15 and 28) stand next to the aisle's sliding doors: their doors never
        /// open, so they are never the rogue rack, a decoy or openable.
        /// </summary>
        public static bool IsEndRack(int number)
        {
            int inRow = (number - 1) % HallContract.RacksPerRow;
            return inRow == 0 || inRow == HallContract.RacksPerRow - 1;
        }

        /// <summary>Makes the case. Needs at least two hall rows (the relay node must be in another row than the rogue node).</summary>
        public static RunCase Create(IReadOnlyList<HallNode> nodes, int seed, RunTuning tuning = null)
        {
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));
            tuning = tuning ?? new RunTuning();
            tuning.Validate();

            var list = nodes.ToList();
            if (list.Count != list.Distinct().Count()) throw new ArgumentException("The hall has two nodes with the same code.", nameof(nodes));
            if (list.Select(node => node.Row).Distinct().Count() < 2)
            {
                throw new ArgumentException("The case needs a hall with at least two rows of nodes.", nameof(nodes));
            }

            // The order of the draws is fixed: changing it changes every case.
            var random = new Random(seed);

            var rogueNode = list[random.Next(list.Count)];
            var rogueAisle = (HallAisle)random.Next(HallContract.PodsPerTile);
            var inner = Enumerable.Range(1, HallContract.PodRackSlots).Where(number => !IsEndRack(number)).ToList();
            int rogueNumber = inner[random.Next(inner.Count)];
            var rogueRack = new RackId(rogueNode, rogueAisle, rogueNumber);

            var relayChoices = list.Where(node => node.Row != rogueNode.Row).ToList();
            var relayNode = relayChoices[random.Next(relayChoices.Count)];
            var relayAisle = (HallAisle)random.Next(HallContract.PodsPerTile);

            int decoyCount = tuning.MinDecoys + random.Next(tuning.MaxDecoys - tuning.MinDecoys + 1);
            var numbers = inner.Where(number => number != rogueNumber).ToList();
            Shuffle(numbers, random);
            var decoyRacks = numbers.Take(decoyCount).OrderBy(number => number).Select(number => new RackId(rogueNode, rogueAisle, number)).ToList();

            bool swap = random.Next(2) == 1;
            var powerFirst = swap ? relayNode : rogueNode;
            var powerSecond = swap ? rogueNode : relayNode;

            var amps = new Dictionary<HallNode, float>();
            foreach (var node in list)
            {
                var band = node == rogueNode || node == relayNode ? tuning.HighFeederAmps : tuning.NormalFeederAmps;
                amps[node] = Round(band.Lerp((float)random.NextDouble()), band);
            }

            // Doors that open: the rogue rack, the decoys, the relay node's hot aisle, and a few others anywhere in the hall.
            var open = new HashSet<RackId> { rogueRack };
            foreach (var decoy in decoyRacks) open.Add(decoy);
            foreach (int number in inner) open.Add(new RackId(relayNode, relayAisle, number));
            var others = new List<RackId>();
            foreach (var node in list)
            {
                for (int slot = 0; slot < HallContract.TileRackSlots; slot++)
                {
                    var rack = RackId.FromTileSlot(node, slot);
                    if (!IsEndRack(rack.Number) && !open.Contains(rack)) others.Add(rack);
                }
            }
            Shuffle(others, random);
            foreach (var rack in others.Take(tuning.ExtraOpenableRacks)) open.Add(rack);

            // The cooling plant (drawn last, so the cases made before it existed stay the same for every seed).
            var rogueAisleId = rogueRack.AisleId;
            var relayAisleId = new AisleId(relayNode, relayAisle);
            bool swapAisles = random.Next(2) == 1;
            var hotFirst = swapAisles ? relayAisleId : rogueAisleId;
            var hotSecond = swapAisles ? rogueAisleId : relayAisleId;
            var aisles = new List<AisleId>();
            var returnLine = new Dictionary<AisleId, float>();
            foreach (var node in list)
            {
                for (int pod = 0; pod < HallContract.PodsPerTile; pod++)
                {
                    var aisle = new AisleId(node, (HallAisle)pod);
                    aisles.Add(aisle);
                    var band = aisle == rogueAisleId || aisle == relayAisleId ? tuning.HotReturnLineTemperature : tuning.NormalReturnLineTemperature;
                    returnLine[aisle] = Round(band.Lerp((float)random.NextDouble()), band);
                }
            }

            return new RunCase(seed, tuning, list, rogueRack, relayNode, relayAisle, decoyRacks, powerFirst, powerSecond, amps, open,
                hotFirst, hotSecond, returnLine, aisles);
        }

        private static void Shuffle<T>(IList<T> items, Random random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        /// <summary>The current on a node's feeder in amperes (the clamp meter reading). Rogue and relay read in the high band.</summary>
        public float GetFeederAmps(HallNode node)
        {
            if (!feederAmps.TryGetValue(node, out float amps)) throw new ArgumentException($"{node} is not a node of this hall.", nameof(node));
            return amps;
        }

        /// <summary>True when the feeder reads in the high band: the rogue node and the relay node.</summary>
        public bool IsHighDraw(HallNode node) => node == RogueNode || node == RelayNode;

        /// <summary>Which node each numbered cable of the switchgear feeds.</summary>
        public FeederWiring Wiring { get; }

        /// <summary>The current on cable <paramref name="cable"/> in amperes: its node's feeder.</summary>
        public float GetCableAmps(int cable) => GetFeederAmps(Wiring.NodeOfCable(cable));

        /// <summary>How long the clamp meter needs to settle on cable <paramref name="cable"/>: the same every time in a run.</summary>
        public float GetClampSettleSeconds(int cable) =>
            Tuning.ClampSettleSeconds.Lerp((float)new Random(StableHash.Combine(Seed, ClampStream + cable)).NextDouble());

        private const int ClampStream = 0x434C414D;
        private const int RhythmStream = 0x52485954;

        /// <summary>The burst rhythm of the AI's outgoing stream (its own random stream, so the rest of the case stays as it was).</summary>
        public BurstRhythm StreamRhythm { get; }

        public RackKind GetKind(RackId rack)
        {
            if (rack == RogueRack) return RackKind.Rogue;
            if (decoys.Contains(rack)) return RackKind.Decoy;
            if (rack.Node == RelayNode && rack.Aisle == RelayAisle) return RackKind.Relay;
            return RackKind.Normal;
        }

        /// <summary>
        /// What the rack shows. The numbers are drawn from a hash of the seed and the rack, so a rack always reads the
        /// same, whatever order the racks are looked at.
        /// </summary>
        public RackReading GetReading(RackId rack)
        {
            if (!feederAmps.ContainsKey(rack.Node)) throw new ArgumentException($"{rack} is not a rack of this hall.", nameof(rack));

            var kind = GetKind(rack);
            var band = kind == RackKind.Rogue ? Tuning.RogueRackTemperature
                : kind == RackKind.Decoy ? Tuning.DecoyRackTemperature
                : kind == RackKind.Relay ? Tuning.RelayRackTemperature
                : Tuning.NormalRackTemperature;

            var random = new Random(StableHash.Combine(Seed, rack.GetHashCode()));
            float temperature = Round(band.Lerp((float)random.NextDouble()), band);

            switch (kind)
            {
                case RackKind.Rogue: return new RackReading(kind, temperature, RackFans.Loud, RackLoad.FullAccelerators);
                case RackKind.Decoy: return new RackReading(kind, temperature, RackFans.Stopped, RackLoad.Low);
                case RackKind.Relay: return new RackReading(kind, temperature, RackFans.Running, RackLoad.NetworkOnly);
                default: return new RackReading(kind, temperature, RackFans.Running, RackLoad.Mixed);
            }
        }

        /// <summary>
        /// The front temperature of a rack that is not part of the hall (the security office's racks): a normal rack, the same every time for the
        /// same <paramref name="key"/> (any number that tells the racks apart).
        /// </summary>
        public float GetBackgroundRackTemperature(int key)
        {
            var band = Tuning.NormalRackTemperature;
            var random = new Random(StableHash.Combine(Seed, key));
            return Round(band.Lerp((float)random.NextDouble()), band);
        }

        /// <summary>The clue the network room gives: the rogue node's hall row.</summary>
        public HallRowClue CreateHallRowClue() => new HallRowClue(RogueNode.Row);

        /// <summary>The clue the cooling plant gives: the two hot aisles, in random order.</summary>
        public AisleClue CreateAisleClue() => new AisleClue(HotAisleFirst, HotAisleSecond);

        /// <summary>The clue the power room gives: the rogue node and the relay node, in random order.</summary>
        public PowerClue CreatePowerClue() => new PowerClue(PowerFirst, PowerSecond);

        // One decimal, kept inside the band.
        private static float Round(float value, ValueRange band)
        {
            float rounded = (float)Math.Round(value, 1);
            return Math.Min(band.Max, Math.Max(band.Min, rounded));
        }
    }
}
