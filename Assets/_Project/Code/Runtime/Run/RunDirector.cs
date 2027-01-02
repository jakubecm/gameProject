using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Runs one run of the core loop (docs/core-loop.md) in <c>Main</c>. After <see cref="LevelBuilder.LevelBuilt"/> it makes the case from a
    /// seed (<see cref="RunCase"/>), lets the case decide which hall racks open, spawns the prototype stations in the network room and the
    /// power room, shows the briefing, and ticks the <see cref="RunState"/> while the game is being played. Stations and racks talk to it;
    /// <see cref="GameFlow"/> listens to <see cref="RunEnded"/> for the end screen.
    ///
    /// Every new run is a rebuilt level (the same code as the debug menu's "Rebuild the level"), so racks, stations and the player start fresh.
    /// </summary>
    public class RunDirector : MonoBehaviour
    {
        /// <summary>Seconds a message stays on the screen.</summary>
        private const float ClueToastSeconds = 9f;

        [SerializeField] private LevelBuilder levelBuilder;
        [Tooltip("Data/Run/run_texts.json")]
        [SerializeField] private TextAsset textsFile;
        [Tooltip("Prefabs/Props/ServiceTablet: the tablet the player carries.")]
        [SerializeField] private ServiceTablet tabletPrefab;
        [Tooltip("Data/Run/operator_chat.json: what Dispatch says.")]
        [SerializeField] private TextAsset chatFile;
        [Tooltip("Prefabs/Props/IrThermometer and ClampMeter: the tools on the bench and in the hand.")]
        [SerializeField] private GameObject thermometerPrefab;
        [SerializeField] private GameObject clampMeterPrefab;

        private GameFlow gameFlow;
        private bool flowHooked;
        private RunTexts texts;
        private RunOverlay overlay;
        private HeldTablet tablet;
        private HeldTools hands;
        private ChatScript chatScript;
        private DispatchChat chat;
        private readonly ITopicMemory topicMemory = new FileTopicMemory();
        private IrThermometer thermometer;
        private ClampProbe clamp;
        private StaminaBar staminaBar;
        private FirstPersonController body;
        private RenderTexture diagramPhoto;
        private float traceLockedUntil;
        private TechnicianAccount account;
        private bool quietClue;
        private RunCase runCase;
        private RunState state;
        private int? pendingSeed;
        private int uiDepth;
        private int escapeFrame = -1;
        private readonly HashSet<int> cablesRead = new HashSet<int>();
        private readonly Dictionary<RackId, Rack> hallRacks = new Dictionary<RackId, Rack>();
        private readonly Dictionary<Rack, RackId> rackIds = new Dictionary<Rack, RackId>();

        private PlayerInputReader input;
        private Interactor interactor;
        private InteractionPrompt prompt;

        /// <summary>The texts of the run (never null; a missing file logs an error and gives empty texts).</summary>
        public RunTexts Texts => texts;

        /// <summary>The current run, or null until a level has been built (or if the map has no usable hall).</summary>
        public RunState State => state;

        public RunCase Case => runCase;

        public bool IsPlaying => state != null && state.Phase == RunPhase.Playing;

        /// <summary>The run's own clock (seconds played; stands still in the briefing, in pauses and when frozen). Stations use it for their locks.</summary>
        public float Now => state != null ? state.ElapsedSeconds : 0f;

        public RunOverlay Overlay => overlay;

        public IrThermometer Thermometer => thermometer;

        /// <summary>The missing technician's account of this run.</summary>
        public TechnicianAccount Account => account;

        /// <summary>The stamina bar, once there is a player.</summary>
        public StaminaBar StaminaBar => staminaBar;

        /// <summary>The network room's console, once the level is built.</summary>
        public ConsoleTerminal Console { get; internal set; }

        /// <summary>True once the trace has found the hall row.</summary>
        public bool TraceSolved => state != null && state.Log.TraceRow.HasValue;

        /// <summary>Seconds the console's Trace stays locked after a failed try.</summary>
        public float TraceLockSecondsLeft => Mathf.Max(0f, traceLockedUntil - Now);

        /// <summary>The clamp meter on a cable of the switchgear.</summary>
        public ClampProbe Clamp => clamp;

        /// <summary>The player's photo of the wiring diagram, or null.</summary>
        public Texture DiagramPhoto => diagramPhoto;

        /// <summary>The service tablet in the player's hands, or null before there is a player.</summary>
        public HeldTablet Tablet => tablet;

        /// <summary>The tool in the player's hand, or null before there is a player.</summary>
        public HeldTools Hands => hands;

        public GameObject ToolPrefab(ToolKind tool) => tool == ToolKind.ClampMeter ? clampMeterPrefab : thermometerPrefab;

        /// <summary>The player takes a tool from the world: it is in the hand, and a message says how to use it.</summary>
        public bool PickUpTool(ToolKind tool)
        {
            if (!IsPlaying || !state.Tools.PickUp(tool)) return false;

            overlay.Toast(tool == ToolKind.ClampMeter ? texts.toolClampHint : texts.toolThermometerHint, 7f);
            return true;
        }

        /// <summary>Every tool without fetching it: the debug menu, and a level with no place for the bench.</summary>
        public void GiveAllTools()
        {
            if (state == null) return;
            foreach (ToolKind tool in Enum.GetValues(typeof(ToolKind))) state.Tools.PickUp(tool);
        }

        public void DebugGiveTools() => GiveAllTools();

        /// <summary>The conversation with Dispatch of the current run.</summary>
        public DispatchChat Chat => chat;

        public ChatScript ChatScript => chatScript;

        public LevelBuilder LevelBuilder => levelBuilder;

        public IReadOnlyDictionary<RackId, Rack> HallRacks => hallRacks;

        /// <summary>The id of a hall rack; false for a rack that is not in the hall (the security office's).</summary>
        public bool TryGetRackId(Rack rack, out RackId id)
        {
            id = default;
            return rack != null && rackIds.TryGetValue(rack, out id);
        }

        /// <summary>
        /// The player can act in the world: the run is being played, no panel of the run is open, the input is not taken by a terminal and
        /// nothing but the tablet itself has paused the game (so this also says whether the tablet may be up).
        /// </summary>
        public bool PlayerCanAct
        {
            get
            {
                if (!IsPlaying || uiDepth > 0 || GamePause.IsHeldByOther(tablet)) return false;
                var flow = Flow;
                if (flow != null && flow.State != GameState.Playing) return false;
                if (input == null) input = FindAnyObjectByType<PlayerInputReader>();
                return input == null || input.InputEnabled;
            }
        }

        /// <summary>Debug: the clock does not advance.</summary>
        public bool ClockFrozen { get; set; }

        /// <summary>
        /// True while a panel of the run or the tablet is open (or in the frame it closed) or the player sits at the console: <see cref="GameFlow"/> then
        /// leaves Escape alone.
        /// </summary>
        public bool ConsumesEscape => uiDepth > 0 || escapeFrame == Time.frameCount || (tablet != null && (tablet.IsUp || tablet.ConsumedEscape))
            || (Console != null && Console.IsInUse);

        /// <summary>A new run was prepared (a level was built): the briefing is next.</summary>
        public event Action<RunState> RunPrepared;

        public event Action<RunSummary> RunEnded;

        private void Awake()
        {
            texts = RunTexts.Parse(textsFile != null ? textsFile.text : null) ?? new RunTexts();
            chatScript = ChatScript.Parse(chatFile != null ? chatFile.text : null);
            overlay = new GameObject("Run Overlay").AddComponent<RunOverlay>();
            overlay.transform.SetParent(transform, false);
            overlay.Init(this);
            thermometer = new GameObject("IR Thermometer").AddComponent<IrThermometer>();
            thermometer.transform.SetParent(transform, false);
            thermometer.Init(this);
            clamp = new GameObject("Clamp Probe").AddComponent<ClampProbe>();
            clamp.transform.SetParent(transform, false);
            clamp.Init(this);
        }

        private void OnEnable()
        {
            if (levelBuilder != null) levelBuilder.LevelBuilt += OnLevelBuilt;
        }

        private void OnDisable()
        {
            if (levelBuilder != null) levelBuilder.LevelBuilt -= OnLevelBuilt;
            NightClock.Source = null;
        }

        private void Update()
        {
            if (state != null)
            {
                EnsureTablet();
                EnsureHands();
                EnsureBody();
            }
            ShowUnread();
            if (state == null || state.Phase != RunPhase.Playing) return;

            var flow = Flow;
            if (flow != null && flow.State != GameState.Playing) return;
            if (!ClockFrozen) state.Tick(Time.deltaTime);
            // Typing takes real time, so Dispatch also answers while the tablet has the game paused.
            chat?.Update(Time.unscaledDeltaTime);
        }

        // A corner line while messages wait, unless the tablet is up anyway.
        private void ShowUnread()
        {
            bool waiting = IsPlaying && chat != null && chat.Unread > 0 && !(tablet != null && tablet.IsUp);
            overlay.Notice = waiting ? RunTexts.Fill(texts.chatUnread, "count", chat.Unread.ToString()) : string.Empty;
        }

        private GameFlow Flow
        {
            get
            {
                if (gameFlow == null) gameFlow = FindAnyObjectByType<GameFlow>();
                if (gameFlow != null && !flowHooked)
                {
                    flowHooked = true;
                    gameFlow.StateChanged += OnFlowStateChanged;
                }
                return gameFlow;
            }
        }

        private void OnFlowStateChanged(GameState flowState)
        {
            if (flowState == GameState.Playing) TryShowBriefing();
        }

        // ---------------------------------------------------------------- a new run

        private void OnLevelBuilt(LevelBuilder builder)
        {
            ResetUi();
            if (tablet != null)
            {
                tablet.LowerNow();
                tablet.Tablet.ResetForRun();
            }
            hallRacks.Clear();
            rackIds.Clear();
            cablesRead.Clear();
            account = null;
            traceLockedUntil = 0f;
            Console = null;
            clamp.Release();
            ForgetPhoto();
            state = null;
            runCase = null;
            chat = null;
            if (builder.Layout == null) return;

            var plan = HallPlan.Create(builder.Layout);
            var nodes = HallNode.FromPlan(plan);
            if (nodes.Select(node => node.Row).Distinct().Count() < 2)
            {
                Debug.LogError("RunDirector: the map needs a hall with at least two rows of nodes to make a case.", this);
                return;
            }

            int seed = pendingSeed ?? NewSeed();
            pendingSeed = null;
            runCase = RunCase.Create(nodes, seed);
            state = new RunState(runCase);
            state.ClueFound += OnClueFound;
            state.WrongDisconnect += OnWrongDisconnect;
            state.RunEnded += OnStateEnded;
            account = TechnicianAccount.Create(runCase, texts.dogNames);
            account.AccessGranted += UnlockAisles;
            // After the director's own listeners, so a clue is logged before the operator answers it.
            chat = new DispatchChat(state, chatScript.Graph, topicMemory);
            NightClock.Source = () => state != null ? state.ElapsedSeconds : 0f;

            foreach (var pair in RackPlacement.ApplyCase(builder.GetComponentsInChildren<Rack>(), runCase, plan, builder.transform, LevelBuilder.RackSeed))
            {
                hallRacks[pair.Key] = pair.Value;
                rackIds[pair.Value] = pair.Key;
                var station = pair.Value.GetComponent<RackStation>() ?? pair.Value.gameObject.AddComponent<RackStation>();
                station.Init(this, pair.Key, pair.Value);
            }
            StationSpawner.Spawn(this, builder);
            foreach (var machine in builder.GetComponentsInChildren<CoffeeMachine>()) WatchCoffee(machine);
            TechnicianSetup.Build(this, builder);
            EnsureTablet();

            RunPrepared?.Invoke(state);
            TryShowBriefing();
        }

        // The tablet hangs on the player's camera. Made when there is a player, and again if the player was rebuilt.
        private void EnsureTablet()
        {
            if (tablet != null || tabletPrefab == null || levelBuilder == null || levelBuilder.Player == null) return;

            var player = levelBuilder.Player;
            var camera = player.GetComponentInChildren<Camera>(true);
            if (camera == null) return;

            var holder = new GameObject("Held Tablet");
            holder.transform.SetParent(camera.transform, false);
            var model = Instantiate(tabletPrefab, holder.transform);
            // Nothing of it may stand in the way of the view ray or of the player.
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.isStatic = false;
            model.Build(this);

            tablet = holder.AddComponent<HeldTablet>();
            tablet.Init(camera, model, player.GetComponentInChildren<PlayerInputReader>(true), player.GetComponentInChildren<Interactor>(true), () => PlayerCanAct);
            // Putting the tablet away is pulling the cable.
            tablet.Lowered += () =>
            {
                model.CloseLink();
                chat?.LinkClosed();
            };
        }

        // The tool models hang on the player's camera too.
        private void EnsureHands()
        {
            if (hands != null || levelBuilder == null || levelBuilder.Player == null) return;

            var camera = levelBuilder.Player.GetComponentInChildren<Camera>(true);
            if (camera == null) return;

            var holder = new GameObject("Held Tools");
            holder.transform.SetParent(camera.transform, false);
            hands = holder.AddComponent<HeldTools>();
            hands.Init(this, levelBuilder.Player.gameObject);
        }

        // The player's stamina follows the coffee in them, and has its bar.
        private void EnsureBody()
        {
            if (body == null)
            {
                var player = levelBuilder != null ? levelBuilder.Player : null;
                body = player != null ? player.GetComponentInChildren<FirstPersonController>(true) : null;
                if (body == null) return;
                if (staminaBar == null)
                {
                    staminaBar = new GameObject("Stamina Bar").AddComponent<StaminaBar>();
                    staminaBar.transform.SetParent(transform, false);
                }
                staminaBar.Init(this, body);
            }
            body.SprintCapacity = state.Coffee.SprintCapacity;
            body.StaminaRecovery = state.Coffee.StaminaRecovery;
        }

        // A cup is drunk when the machine is done with it; only then does it work.
        private void WatchCoffee(CoffeeMachine machine)
        {
            var before = machine.State;
            machine.StateChanged += now =>
            {
                if (before == CoffeeMachineState.Drinking && now == CoffeeMachineState.Idle && IsPlaying) state.Coffee.Drink();
                before = now;
            };
        }

        private static int NewSeed() => (Environment.TickCount ^ Guid.NewGuid().GetHashCode()) & int.MaxValue;

        /// <summary>Starts a new run: rebuilds the level (the player is back in the lift) with a random seed, or <paramref name="seed"/>.</summary>
        public bool RequestNewRun(int? seed = null)
        {
            if (levelBuilder == null) return false;
            pendingSeed = seed;
            return levelBuilder.Build();
        }

        private void TryShowBriefing()
        {
            if (state == null || state.Phase != RunPhase.Briefing || overlay.BriefingOpen) return;

            var flow = Flow;
            if (flow != null && flow.State != GameState.Playing) return;

            PushUi();
            overlay.ShowBriefing(texts, OnBeginPressed);
        }

        private void OnBeginPressed()
        {
            overlay.HideBriefing();
            PopUi();
            if (state == null || state.Phase != RunPhase.Briefing) return;

            state.Begin();
            LockAisles();
            overlay.Toast(texts.runStartedHint, 6f);
        }

        // ---------------------------------------------------------------- what stations and racks call

        /// <summary>A clue was found. Returns false if the run is not being played or the player had this clue already.</summary>
        public bool ReportClue(IClue clue) => IsPlaying && state.ReportClue(clue);

        /// <summary>A rack was disconnected. Returns true when it was the rogue rack (the run is won).</summary>
        public bool Disconnect(RackId rack) => IsPlaying && state.Disconnect(rack);

        /// <summary>A jumper of the patch cabinet is pulled: says what it did.</summary>
        public JumperPull PullJumper(int jumper)
        {
            if (!IsPlaying) return JumperPull.Nothing;

            var result = state.PullJumper(jumper);
            // A drop can end the run; then the end screen speaks.
            if (result == JumperPull.Throttled) overlay.Toast(texts.jumperThrottled, 6f);
            else if (result == JumperPull.Dropped && IsPlaying) overlay.Toast(texts.jumperDropped, 6f);
            return result;
        }

        /// <summary>The console's trace ended: solved gives the hall row, failed locks it for a while.</summary>
        public void FinishTrace(MinigameResult result)
        {
            if (!IsPlaying || TraceSolved || TraceLockSecondsLeft > 0f) return;

            if (result.Success)
            {
                // Noted as the trace's own find, also when the technician's messages had named the row already.
                state.Log.RecordRow(runCase.RogueNode.Row);
                ReportClue(runCase.CreateHallRowClue());
            }
            else traceLockedUntil = Now + runCase.Tuning.StationLockSeconds;
        }

        // ---------------------------------------------------------------- the technician's account

        // The cold aisles are shut to the player's badge when the run begins (not before: the menu's camera flies through them).
        private void LockAisles()
        {
            foreach (var door in levelBuilder.GetComponentsInChildren<AisleDoor>())
            {
                var at = door.transform.position;
                var nearest = hallRacks.OrderBy(pair => (pair.Value.transform.position - at).sqrMagnitude).First().Key;
                door.IsLocked = true;
                var notice = door.GetComponent<AisleDoorNotice>() ?? door.gameObject.AddComponent<AisleDoorNotice>();
                notice.enabled = true;
                notice.Init(this, door, nearest.AisleId);
            }
        }

        // With his access on the badge every cold aisle opens, but those sealed before tonight.
        private void UnlockAisles()
        {
            foreach (var notice in levelBuilder.GetComponentsInChildren<AisleDoorNotice>())
            {
                if (account.IsSealed(notice.Aisle)) continue;
                notice.Door.IsLocked = false;
                notice.enabled = false;
            }
        }

        /// <summary>The door log was opened: the sealed aisles go to the tablet's log and rule their racks out.</summary>
        public void ReadDoorLog()
        {
            if (!IsPlaying || account == null || !account.LoggedIn) return;
            state.Log.RecordDoorLog(account.Sealed);
            ReportClue(account.CreateExclusionClue());
        }

        /// <summary>His messages were opened: the row they point to goes to the tablet's log, the same clue the trace gives.</summary>
        public void ReadMessages()
        {
            if (!IsPlaying || account == null || !account.LoggedIn) return;
            bool first = !state.Log.MessageRow.HasValue;
            state.Log.RecordMessageRow(account.HintRow);
            quietClue = true;
            ReportClue(new HallRowClue(account.HintRow));
            quietClue = false;
            if (first)
            {
                overlay.Toast(RunTexts.Fill(texts.messageRowClue, "technician", chatScript.Graph.Technician, "row", account.HintRow.ToString(CultureInfo.InvariantCulture)), ClueToastSeconds);
            }
        }

        /// <summary>Puts his access to the cold aisles on the player's badge (only from inside the account).</summary>
        public bool GrantAisleAccess() => IsPlaying && account != null && account.GrantAccess();

        /// <summary>Debug: into the account and the aisles without the password.</summary>
        public void DebugGrantAccess()
        {
            if (!IsPlaying || account == null) return;
            account.CrackedLogin();
            account.GrantAccess();
        }

        /// <summary>Sends a line of the Case log to Dispatch and brings the Chat to the front. False if it was sent before.</summary>
        public bool SendFact(CaseFacts.Entry entry)
        {
            if (chat == null || !chat.Send(entry.Fact, entry.Message)) return false;

            if (tablet != null && tablet.IsUp) tablet.Tablet.Desktop.Open(tablet.Tablet.Chat);
            return true;
        }

        /// <summary>
        /// Plugs the tablet into a rack's management port: it comes up with the Link program, the game is not paused, and the Breach runs
        /// there. <paramref name="done"/> gets the result; unplugging (Tab, Escape) gives none. Returns false if the tablet cannot be taken up.
        /// </summary>
        public bool ConnectRack(RackId rack, Action<MinigameResult> done)
        {
            if (tablet == null || !PlayerCanAct) return false;

            tablet.Raise(pauseGame: false);
            if (!tablet.IsUp) return false;

            var upload = state.OpenUpload(rack);
            bool sent = false;
            string throttled = RunTexts.Fill(texts.uploadThrottled, "seconds", Mathf.RoundToInt(runCase.Tuning.ThrottleDurationSeconds).ToString());
            tablet.Tablet.OpenLink(rack.ToString(), upload,
                () =>
                {
                    sent = state.ThrottleByUpload();
                    overlay.Toast(sent ? throttled : texts.uploadThrottleBusy, 5f);
                },
                result =>
                {
                    tablet.Lower();
                    if (result.Success)
                    {
                        string access = RunTexts.Fill(texts.linkAccess, "rack", rack.ToString());
                        // Both went through at once: the one message says both.
                        overlay.Toast(sent ? access + "\n" + throttled : access, 6f);
                    }
                    else chat?.LinkFailed(rack);
                    done?.Invoke(result);
                });
            chat?.LinkOpened(rack);
            return true;
        }

        /// <summary>
        /// The clamp meter settled on a cable: the reading goes to the tablet's log. Having read both high cables gives the power clue.
        /// </summary>
        public float ReadCable(int cable)
        {
            float amps = runCase.GetCableAmps(cable);
            cablesRead.Add(cable);
            state.Log.RecordCable(cable, amps);
            overlay.Toast(RunTexts.Fill(texts.cableReading, "cable", cable.ToString(CultureInfo.InvariantCulture),
                "amps", amps.ToString("0", CultureInfo.InvariantCulture)), 5f);
            var wiring = runCase.Wiring;
            if (cablesRead.Contains(wiring.CableOf(runCase.RogueNode)) && cablesRead.Contains(wiring.CableOf(runCase.RelayNode)))
            {
                ReportClue(runCase.CreatePowerClue());
            }
            return amps;
        }

        public bool HasReadCable(int cable) => cablesRead.Contains(cable);

        /// <summary>The tablet photographs the wiring diagram: the Case app shows the picture from now on.</summary>
        public void TakeDiagramPhoto(WiringDiagram diagram)
        {
            if (!IsPlaying || diagram == null) return;

            ForgetPhoto();
            diagramPhoto = diagram.Photograph();
            state.Log.RecordDiagramPhoto();
            overlay.Toast(texts.diagramSaved, 5f);
        }

        private void ForgetPhoto()
        {
            if (diagramPhoto == null) return;
            diagramPhoto.Release();
            Destroy(diagramPhoto);
            diagramPhoto = null;
        }

        /// <summary>
        /// The return-line board: reads all twelve return lines into the tablet's log and gives the aisle clue (the two aisles that run hot).
        /// Returns the clue, also when the player had it already.
        /// </summary>
        public AisleClue ReadReturnLines()
        {
            state.Log.RecordReturnLines(runCase.Aisles.Select(aisle => (aisle, runCase.GetReturnLineTemperature(aisle, state.Exfiltration))));
            var clue = runCase.CreateAisleClue();
            ReportClue(clue);
            return clue;
        }

        /// <summary>The player looked inside an open rack (fans and load).</summary>
        public void NoteInspection(RackId rack)
        {
            if (state == null) return;
            var reading = runCase.GetReading(rack);
            state.Log.RecordInspection(rack, reading.Fans, reading.Load);
        }

        /// <summary>The IR thermometer was held on a hall rack long enough to read it: the front temperature goes to the tablet's log.</summary>
        public void NoteTemperature(RackId rack, float celsius)
        {
            if (state != null) state.Log.RecordTemperature(rack, celsius);
        }

        /// <summary>The sentence a clue is shown as, from the texts file.</summary>
        public string ClueSentence(IClue clue)
        {
            switch (clue)
            {
                case HallRowClue row:
                    return RunTexts.Fill(texts.hallRowClue, "row", row.Row.ToString());
                case PowerClue power:
                    // The player sees cables, never nodes: matching them to the diagram is their job.
                    int one = runCase.Wiring.CableOf(power.First);
                    int other = runCase.Wiring.CableOf(power.Second);
                    return RunTexts.Fill(texts.powerClue, "first", Math.Min(one, other).ToString(CultureInfo.InvariantCulture),
                        "second", Math.Max(one, other).ToString(CultureInfo.InvariantCulture));
                case ExclusionClue exclusion:
                    return RunTexts.Fill(texts.exclusionClue, "aisles", string.Join(", ", exclusion.Aisles.Select(sealedAisle => sealedAisle.Code)));
                case AisleClue aisle:
                    return RunTexts.Fill(texts.aisleClue, "first", aisle.First.Code, "second", aisle.Second.Code);
                default:
                    return clue.Key;
            }
        }

        private void OnClueFound(IClue clue)
        {
            // Every clue's raw facts are logged where they are found; a few say so in their own words.
            if (!quietClue) overlay.Toast(ClueSentence(clue), ClueToastSeconds);
        }

        private void OnWrongDisconnect(RackId rack)
        {
            state.Log.RecordPulled(rack);
            var messages = texts.wrongDisconnectMessages;
            if (messages == null || messages.Length == 0) return;
            string message = messages[UnityEngine.Random.Range(0, messages.Length)];
            overlay.Toast(RunTexts.Fill(message, "rack", rack.ToString()), 8f);
        }

        private void OnStateEnded(RunSummary summary)
        {
            if (Console != null) Console.LeaveNow();
            ResetUi();
            RunEnded?.Invoke(summary);
        }

        // ---------------------------------------------------------------- panels that take the mouse (briefing, minigames)

        /// <summary>A panel of the run opened: the player stands still, the cursor is free. Pair with <see cref="PopUi"/>.</summary>
        public void PushUi()
        {
            if (uiDepth++ == 0) ApplyUi(true);
        }

        public void PopUi()
        {
            if (uiDepth == 0) return;
            if (--uiDepth == 0)
            {
                escapeFrame = Time.frameCount;
                ApplyUi(false);
            }
        }

        // The run ended or a new one starts: nothing of the old panels stays.
        private void ResetUi()
        {
            // Before the end screen freezes the game: the tablet lets go of its own pause.
            if (tablet != null) tablet.Lower();
            overlay.HideAll();
            uiDepth = 0;
        }

        private void ApplyUi(bool blocked)
        {
            if (input == null) input = FindAnyObjectByType<PlayerInputReader>();
            if (interactor == null) interactor = FindAnyObjectByType<Interactor>();
            if (prompt == null) prompt = FindAnyObjectByType<InteractionPrompt>();

            // Giving everything back only while the game is being played: menus and the end screen own the input then.
            var flow = Flow;
            if (!blocked && flow != null && flow.State != GameState.Playing) return;

            if (input != null) input.InputEnabled = !blocked;
            if (interactor != null) interactor.enabled = !blocked;
            if (prompt != null) prompt.SetVisible(!blocked);
            Cursor.lockState = blocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = blocked;
        }

        // ---------------------------------------------------------------- debug (F1)

        /// <summary>The whole solution as text, for the debug menu.</summary>
        public string SolutionText()
        {
            if (runCase == null) return "No run.";
            string decoys = string.Join(", ", runCase.Decoys.Select(rack => rack.ToString()));
            return $"Seed {runCase.Seed}\nRogue rack: {runCase.RogueRack}\nRelay node: {runCase.RelayNode} (hot aisle {runCase.RelayAisle})\n" +
                   $"Decoys: {decoys}\nAccount password: {account.Password}; sealed: {string.Join(", ", account.Sealed.Select(entry => entry.Aisle.Code))}\nStream jumper: {(state.Patch.Carrier < 0 ? "none (switch cooling down)" : (state.Patch.Carrier + 1).ToString())} " +
                   $"(rhythm {runCase.StreamRhythm})\nPower clue: {runCase.PowerFirst}, {runCase.PowerSecond}\nCables: " +
                   string.Join(", ", Enumerable.Range(1, runCase.Wiring.Count).Select(cable => $"{cable}={runCase.Wiring.NodeOfCable(cable).Code}")) +
                   $"\nHot aisles: {runCase.HotAisleFirst}, {runCase.HotAisleSecond}\nOpenable racks: {runCase.OpenableRacks.Count}\n" +
                   $"Candidates: {string.Join(", ", state.Candidates.Nodes.Select(node => node.Code))} | aisles {state.Candidates.Aisles.Count}" +
                   (state.Candidates.IsSingleAisle ? $" ({state.Candidates.SingleAisle})" : string.Empty);
        }

        public void DebugAddExfiltration(float amount)
        {
            if (IsPlaying) state.AddExfiltration(amount);
        }

        /// <summary>Solves the minigame that is open (the tablet's Link or the console's Trace), if any. Returns false when none is open.</summary>
        public bool DebugSolvePlaceholder()
        {
            if (tablet != null && tablet.Tablet.Link.IsConnected)
            {
                tablet.Tablet.Link.Solve();
                return true;
            }
            if (Console == null || !Console.IsInUse || !Console.Desktop.IsOpen(Console.Trace)) return false;
            Console.Trace.Solve();
            return true;
        }
    }
}
