using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>What has been done at a rack so far.</summary>
    public enum RackStage
    {
        /// <summary>Door open, nothing done: the first E looks inside (fans and load), then E connects to the management port.</summary>
        Idle = 0,

        /// <summary>The Breach minigame was solved: hold E to cut the network.</summary>
        Connected = 1,

        /// <summary>The network is cut: hold E to cut the power, which disconnects the rack.</summary>
        NetworkCut = 2,

        /// <summary>Disconnected. It stays dead; E still reads it.</summary>
        Disconnected = 3,
    }

    /// <summary>
    /// What the player does at a rack of the hall (on the rack's body: the door has its own interactable on F). The station only exists for the
    /// player while the rack's door is open: a closed rack offers nothing on E (its temperature comes from the IR thermometer, <see cref="IrThermometer"/>).
    /// With the door open, the first E looks inside (fans and load, written to the tablet's log); then E connects to the management port (placeholder
    /// Breach), and holding E cuts the network (3 s) and the power (5 s). The rogue rack wins the run; any other rack is a wrong disconnect.
    /// </summary>
    public class RackStation : RunStation
    {
        private RackId id;
        private Rack rack;

        public RackId Id => id;

        public RackStage Stage { get; private set; }

        /// <summary>The player has looked inside this rack (the first E with the door open).</summary>
        public bool HasInspected { get; private set; }

        /// <summary>Open door on a rack that opens: the connection is offered.</summary>
        private bool CanConnect => rack != null && rack.IsOpenable && rack.Door != null && rack.Door.IsOpen;

        public void Init(RunDirector director, RackId rackId, Rack target)
        {
            Bind(director);
            id = rackId;
            rack = target;
            Stage = RackStage.Idle;
            HasInspected = false;

            // The interactor skips a disabled component: the station is there only while the door of a rack that opens is open.
            if (rack != null && rack.Door != null) rack.Door.OpenChanged += OnDoorChanged;
            RefreshEnabled();
        }

        private void RefreshEnabled() => enabled = CanConnect;

        private void OnDestroy()
        {
            if (rack != null && rack.Door != null) rack.Door.OpenChanged -= OnDoorChanged;
        }

        private void OnDoorChanged(RackDoor door, bool open) => RefreshEnabled();

        protected override string ReadyPrompt
        {
            get
            {
                var texts = Director.Texts;
                string code = id.ToString();
                if (Stage == RackStage.Disconnected || !HasInspected) return RunTexts.Fill(texts.rackInspectPrompt, "rack", code);
                switch (Stage)
                {
                    case RackStage.Connected: return RunTexts.Fill(texts.rackCutNetworkPrompt, "rack", code);
                    case RackStage.NetworkCut: return RunTexts.Fill(texts.rackCutPowerPrompt, "rack", code);
                    default: return RunTexts.Fill(texts.rackConnectPrompt, "rack", code);
                }
            }
        }

        public override float HoldDuration
        {
            get
            {
                if (Director == null || Director.Case == null || !CanConnect) return 0f;
                if (Stage == RackStage.Connected) return Director.Case.Tuning.NetworkCutSeconds;
                if (Stage == RackStage.NetworkCut) return Director.Case.Tuning.PowerCutSeconds;
                return 0f;
            }
        }

        // The lock only stops the connection: reading a rack is always possible.
        public override string Prompt => IsLocked && HasInspected && Stage == RackStage.Idle ? base.Prompt : ReadyPrompt;

        protected override bool LockBlocksUse => false;

        protected override void Use() => Act();

        /// <summary>E at the rack, as the interactor does it (public so tests and the debug menu can do it).</summary>
        public void Act()
        {
            if (Director == null || !Director.IsPlaying) return;

            if (!CanConnect) return; // a closed door: nothing to do at the rack
            if (!HasInspected || Stage == RackStage.Disconnected)
            {
                Inspect();
                return;
            }

            switch (Stage)
            {
                case RackStage.Idle:
                    if (IsLocked) return;
                    // The tablet is plugged into the rack's management port; the Breach minigame runs on it.
                    Director.ConnectRack(id, OnBreachResult);
                    break;
                case RackStage.Connected:
                    Stage = RackStage.NetworkCut;
                    Director.Overlay.Toast(RunTexts.Fill(Director.Texts.rackNetworkCutMessage, "rack", id.ToString()), 4f);
                    break;
                case RackStage.NetworkCut:
                    Stage = RackStage.Disconnected;
                    Director.Disconnect(id);
                    break;
            }
        }

        /// <summary>The look inside the open rack, as a message and a line in the tablet's log: fans and load (never the temperature).</summary>
        public void Inspect()
        {
            var texts = Director.Texts;
            var reading = Director.Case.GetReading(id);
            string text = RunTexts.Fill(texts.readoutTemplate,
                "rack", id.ToString(),
                "fans", texts.FansText(reading.Fans),
                "load", texts.LoadText(reading.Load));
            Director.Overlay.Toast(text, 7f);
            Director.NoteInspection(id);
            HasInspected = true;
        }

        private void OnBreachResult(MinigameResult result)
        {
            if (!Director.IsPlaying) return;

            if (result.Success)
            {
                Stage = RackStage.Connected;
                return;
            }
            LockNow();
            Director.Overlay.Toast(Director.Texts.breachLockedMessage, 4f);
        }
    }
}
