using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdShutdown.Core
{
    public enum RunPhase
    {
        /// <summary>The player is in the lift reading the briefing; the clock does not run.</summary>
        Briefing = 0,

        Playing = 1,

        Won = 2,

        Lost = 3,
    }

    public enum RunEndReason
    {
        None = 0,

        /// <summary>The rogue rack was disconnected (the run is won).</summary>
        RogueRackDisconnected = 1,

        /// <summary>The copy reached 100 % (the run is lost).</summary>
        ExfiltrationComplete = 2,
    }

    /// <summary>What the end screen shows.</summary>
    public readonly struct RunSummary
    {
        public RunSummary(RunPhase outcome, RunEndReason reason, float elapsedSeconds, float exfiltration, int wrongDisconnects, int seed)
        {
            Outcome = outcome;
            Reason = reason;
            ElapsedSeconds = elapsedSeconds;
            Exfiltration = exfiltration;
            WrongDisconnects = wrongDisconnects;
            Seed = seed;
        }

        /// <summary><see cref="RunPhase.Won"/> or <see cref="RunPhase.Lost"/> once the run is over (the phase before).</summary>
        public RunPhase Outcome { get; }

        public RunEndReason Reason { get; }

        public float ElapsedSeconds { get; }

        /// <summary>Copy progress, 0 to 1.</summary>
        public float Exfiltration { get; }

        public int WrongDisconnects { get; }

        public int Seed { get; }
    }

    /// <summary>
    /// One run: Briefing -> Playing -> Won / Lost. Owns the exfiltration clock and the candidate set, counts the time,
    /// and raises the events the rest of the game listens to. Pure C#; the Runtime ticks it with the frame time.
    /// </summary>
    public sealed class RunState
    {
        private readonly List<IClue> clues = new List<IClue>();
        private readonly HashSet<string> clueKeys = new HashSet<string>();
        private float lastExfiltration;
        private readonly Dictionary<RackId, BreachPuzzle> uploads = new Dictionary<RackId, BreachPuzzle>();
        private readonly Dictionary<RackId, int> uploadCounts = new Dictionary<RackId, int>();
        private TraceHunt trace;
        private int traces;

        public RunState(RunCase runCase, RunTuning tuning = null)
        {
            Case = runCase ?? throw new ArgumentNullException(nameof(runCase));
            Clock = new ExfiltrationClock(tuning ?? runCase.Tuning);
            Candidates = CandidateSet.All(runCase.Nodes);
            Coffee = new CaffeineBuff(tuning ?? runCase.Tuning);
            Patch = new ThrottlePanel((tuning ?? runCase.Tuning).PatchJumpers, unchecked(runCase.Seed * 911 + 17), runCase.StreamRhythm);
        }

        public RunCase Case { get; }

        public int Seed => Case.Seed;

        public ExfiltrationClock Clock { get; }

        public CandidateSet Candidates { get; }

        /// <summary>The coffee in the player.</summary>
        public CaffeineBuff Coffee { get; }

        /// <summary>The jumpers of the cross-connect cabinet.</summary>
        public ThrottlePanel Patch { get; }

        /// <summary>What the player has measured and read (the tablet's Case app shows it).</summary>
        public RunLog Log { get; } = new RunLog();

        /// <summary>The player's own marks on the hall map (tablet). A new run starts with none.</summary>
        public CaseMarks Marks { get; } = new CaseMarks();

        /// <summary>The tools found and the one in the hand. A new run starts with none.</summary>
        public ToolBelt Tools { get; } = new ToolBelt();

        public RunPhase Phase { get; private set; } = RunPhase.Briefing;

        public RunEndReason EndReason { get; private set; }

        /// <summary>Seconds played since the briefing was confirmed.</summary>
        public float ElapsedSeconds { get; private set; }

        public int WrongDisconnects => Clock.WrongDisconnects;

        public float Exfiltration => Clock.Progress;

        /// <summary>The clues found so far, in the order they were found.</summary>
        public IReadOnlyList<IClue> Clues => clues;

        public bool IsOver => Phase == RunPhase.Won || Phase == RunPhase.Lost;

        /// <summary>The player confirmed the briefing: the clock starts.</summary>
        public event Action RunStarted;

        /// <summary>A new clue was found (never raised twice for the same clue).</summary>
        public event Action<IClue> ClueFound;

        /// <summary>The copy progress changed (0 to 1).</summary>
        public event Action<float> ExfiltrationChanged;

        /// <summary>The uplink was throttled.</summary>
        public event Action Throttled;

        /// <summary>A customer link was dropped at the cross-connect.</summary>
        public event Action LinkDropped;

        /// <summary>A rack that was not the rogue rack was disconnected.</summary>
        public event Action<RackId> WrongDisconnect;

        public event Action<RunSummary> RunEnded;

        /// <summary>The numbers of the run so far; <see cref="RunSummary.Outcome"/> is the current phase until the run is over.</summary>
        public RunSummary Summary => new RunSummary(Phase, EndReason, ElapsedSeconds, Clock.Progress, Clock.WrongDisconnects, Seed);

        /// <summary>Briefing -> Playing.</summary>
        public void Begin()
        {
            if (Phase != RunPhase.Briefing) throw new InvalidOperationException($"The run cannot begin from {Phase}.");
            Phase = RunPhase.Playing;
            lastExfiltration = Clock.Progress;
            RunStarted?.Invoke();
        }

        /// <summary>Advances the time and the copy. Does nothing outside <see cref="RunPhase.Playing"/>.</summary>
        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "Time cannot run backwards.");
            if (Phase != RunPhase.Playing) return;

            ElapsedSeconds += deltaSeconds;
            Clock.Tick(deltaSeconds);
            Patch.Update(Clock);
            Coffee.Tick(deltaSeconds);
            RaiseExfiltrationChanged();
            if (Clock.IsComplete) End(RunPhase.Lost, RunEndReason.ExfiltrationComplete);
        }

        /// <summary>
        /// A clue was found. It narrows the candidates. Returns false (and changes nothing) if the player had it already.
        /// </summary>
        public bool ReportClue(IClue clue)
        {
            if (clue == null) throw new ArgumentNullException(nameof(clue));
            RequirePlaying("find a clue");

            if (!clueKeys.Add(clue.Key)) return false;
            clues.Add(clue);
            Candidates.Apply(clue);
            ClueFound?.Invoke(clue);
            return true;
        }

        /// <summary>Throttles the uplink (see <see cref="ExfiltrationClock.Throttle"/>). Returns false when it is not possible now.</summary>
        public bool Throttle()
        {
            RequirePlaying("throttle the uplink");
            if (!Clock.Throttle()) return false;
            Patch.Update(Clock);
            Throttled?.Invoke();
            return true;
        }

        /// <summary>
        /// The player pulled a jumper of the cross-connect cabinet: the stream's one throttles the uplink, any other drops a customer link
        /// (<see cref="ThrottlePanel.Pull"/>). A dropped link can lose the run.
        /// </summary>
        public JumperPull PullJumper(int jumper)
        {
            RequirePlaying("pull a jumper");
            var result = Patch.Pull(jumper, Clock);
            if (result == JumperPull.Throttled) Throttled?.Invoke();
            else if (result == JumperPull.Dropped)
            {
                LinkDropped?.Invoke();
                RaiseExfiltrationChanged();
                if (Clock.IsComplete) End(RunPhase.Lost, RunEndReason.ExfiltrationComplete);
            }
            return result;
        }

        /// <summary>
        /// The trace at the console: the same one as long as it is not finished (walking away is no new try); after a fail the next one is new.
        /// </summary>
        public TraceHunt OpenTrace()
        {
            RequirePlaying("start a trace");
            if (trace != null && trace.State != TraceState.Failed) return trace;

            var rows = Case.Nodes.Select(node => node.Row).Distinct().OrderBy(row => row).ToList();
            var tuning = Case.Tuning;
            int seed = unchecked(Seed * 613 + 29 + traces++);
            return trace = TraceHunt.Create(tuning.TraceFor(tuning.Difficulty), rows, Case.RogueNode.Row, Case.RelayNode.Row, Case.StreamRhythm, seed);
        }

        /// <summary>
        /// The upload puzzle of a rack. Plugging in again gets the same puzzle as long as it is not finished (pulling the cable is no new
        /// try); after a win or a fail the next one is new. Seeded by the run, the rack and the number of puzzles the rack has had.
        /// </summary>
        public BreachPuzzle OpenUpload(RackId rack)
        {
            RequirePlaying("start an upload");
            if (uploads.TryGetValue(rack, out var puzzle) && puzzle.State == BreachState.Playing) return puzzle;

            uploadCounts.TryGetValue(rack, out int count);
            uploadCounts[rack] = count + 1;
            // Not string.GetHashCode: the same run seed must give the same puzzle on every machine.
            int seed = unchecked(Seed * 397 + count);
            foreach (char c in rack.ToString()) seed = unchecked(seed * 31 + c);

            var tuning = Case.Tuning;
            return uploads[rack] = new BreachPuzzle(tuning.BreachFor(tuning.Difficulty), seed);
        }

        /// <summary>
        /// An upload completed its throttle sequence: the same throttle and cooldown as the cross-connect's. False (nothing happens) while the
        /// uplink is throttled already or cooling down.
        /// </summary>
        public bool ThrottleByUpload() => Throttle();

        /// <summary>Adds copy progress at once (the debug menu). Can lose the run.</summary>
        public void AddExfiltration(float amount)
        {
            RequirePlaying("add progress");
            Clock.AddProgress(amount);
            RaiseExfiltrationChanged();
            if (Clock.IsComplete) End(RunPhase.Lost, RunEndReason.ExfiltrationComplete);
        }

        /// <summary>
        /// The player disconnected a rack. The rogue rack wins the run; any other rack is a wrong disconnect (progress
        /// jumps, the copy speeds up), which can also lose the run. Returns true when it was the rogue rack.
        /// </summary>
        public bool Disconnect(RackId rack)
        {
            RequirePlaying("disconnect a rack");

            if (rack == Case.RogueRack)
            {
                End(RunPhase.Won, RunEndReason.RogueRackDisconnected);
                return true;
            }

            Clock.WrongDisconnect();
            WrongDisconnect?.Invoke(rack);
            RaiseExfiltrationChanged();
            if (Clock.IsComplete) End(RunPhase.Lost, RunEndReason.ExfiltrationComplete);
            return false;
        }

        private void RaiseExfiltrationChanged()
        {
            float now = Clock.Progress;
            if (now == lastExfiltration) return;
            lastExfiltration = now;
            ExfiltrationChanged?.Invoke(now);
        }

        private void End(RunPhase outcome, RunEndReason reason)
        {
            Phase = outcome;
            EndReason = reason;
            RunEnded?.Invoke(new RunSummary(outcome, reason, ElapsedSeconds, Clock.Progress, Clock.WrongDisconnects, Seed));
        }

        private void RequirePlaying(string what)
        {
            if (Phase != RunPhase.Playing) throw new InvalidOperationException($"Cannot {what}: the run is {Phase}.");
        }
    }
}
