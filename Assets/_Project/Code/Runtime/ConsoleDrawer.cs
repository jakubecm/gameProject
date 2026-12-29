using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The pull-out console of the meet-me room's console rack: shut it is flush with the rack, its display folded onto the keyboard. Opening
    /// slides the drawer out (the middle rails half as far as the pan) and then raises the display; shutting does the same backwards. The
    /// geometry is authored pulled out with the display up, which is the pose at <see cref="Amount"/> 1.
    /// </summary>
    public class ConsoleDrawer : MonoBehaviour
    {
        private const float SlideSeconds = 0.6f;
        private const float LidSeconds = 0.4f;

        [SerializeField] private Transform middle;
        [SerializeField] private Transform pan;
        [SerializeField] private Transform lid;
        [SerializeField] private GameObject cable;
        [SerializeField] private float travel;
        [SerializeField] private Quaternion lidOpen;

        private float amount;
        private float target;

        /// <summary>How far open: 0 shut, 1 pulled out with the display up.</summary>
        public float Amount => amount;

        /// <summary>True from the moment it is told to open until it is told to shut.</summary>
        public bool IsOpen => target > 0f;

        /// <summary>Set by the model, in the open pose.</summary>
        public void Assemble(Transform middleRails, Transform panGroup, Transform display, GameObject lead, float drawerTravel)
        {
            middle = middleRails;
            pan = panGroup;
            lid = display;
            cable = lead;
            travel = drawerTravel;
            lidOpen = display.localRotation;
        }

        public void Open() => target = 1f;

        public void Close() => target = 0f;

        /// <summary>Shut at once, without a movement.</summary>
        public void Shut()
        {
            amount = 0f;
            target = 0f;
            Apply();
        }

        /// <summary>Moves the drawer on its way (tests drive it without a player loop).</summary>
        public void Step(float deltaSeconds)
        {
            if (Mathf.Approximately(amount, target)) return;
            amount = Mathf.MoveTowards(amount, target, deltaSeconds / (SlideSeconds + LidSeconds));
            Apply();
        }

        // Real time: the drawer also moves while something else has the game paused.
        private void Update() => Step(Time.unscaledDeltaTime);

        private void Apply()
        {
            float passed = amount * (SlideSeconds + LidSeconds);
            float slide = Mathf.SmoothStep(0f, 1f, passed / SlideSeconds);
            float raise = Mathf.SmoothStep(0f, 1f, (passed - SlideSeconds) / LidSeconds);
            if (middle != null) middle.localPosition = new Vector3(0f, 0f, -travel / 2f * (1f - slide));
            if (pan != null) pan.localPosition = new Vector3(0f, 0f, -travel * (1f - slide));
            if (lid != null) lid.localRotation = Quaternion.Slerp(Quaternion.identity, lidOpen, raise);
            if (cable != null) cable.SetActive(amount >= 0.99f);
        }
    }
}
