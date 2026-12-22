using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// A thing in the world the run uses: an <see cref="IInteractable"/> that only works while the run is being played and that can be locked
    /// for a while after its minigame was failed (<see cref="Core.RunTuning.StationLockSeconds"/>, counted on the run's own clock).
    /// </summary>
    public abstract class RunStation : MonoBehaviour, IInteractable
    {
        private float lockedUntil = float.NegativeInfinity;

        protected RunDirector Director { get; private set; }

        public bool IsLocked => Director != null && Director.Now < lockedUntil;

        public float LockSecondsLeft => IsLocked ? lockedUntil - Director.Now : 0f;

        /// <summary>What the prompt says while the station is not locked.</summary>
        protected abstract string ReadyPrompt { get; }

        public virtual string Prompt =>
            IsLocked
                ? RunTexts.Fill(Director.Texts.stationLockedPrompt, "prompt", ReadyPrompt, "seconds", Mathf.CeilToInt(LockSecondsLeft).ToString())
                : ReadyPrompt;

        public virtual float HoldDuration => 0f;

        public void Interact(Interactor interactor)
        {
            if (Director == null || !Director.IsPlaying) return;
            if (IsLocked && LockBlocksUse) return;
            Use();
        }

        /// <summary>True when a locked station does nothing at all; a station that can still be read while locked says false and handles the lock itself.</summary>
        protected virtual bool LockBlocksUse => true;

        /// <summary>The player used the station (the run is being played and the station is not locked).</summary>
        protected abstract void Use();

        protected void Bind(RunDirector director) => Director = director;

        /// <summary>Locks the station for the tuned time, from now.</summary>
        protected void LockNow()
        {
            lockedUntil = Director.Now + Director.Case.Tuning.StationLockSeconds;
        }
    }
}
