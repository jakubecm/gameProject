using System;
using System.Collections.Generic;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The places on a switchgear section that the run writes on and uses: its breaker compartments (top to bottom) and the sheet on its
    /// instrument door. On the prefab's root, filled in by the model (<c>Props/Power/Switchgear.cs</c>).
    /// </summary>
    public class SwitchgearCabinet : MonoBehaviour
    {
        [Serializable]
        public class Compartment
        {
            public BreakerDoor door;
            [Tooltip("The collider round the outgoing cable where the clamp goes; its transform is the middle of that piece, +Z along the cable.")]
            public BoxCollider cable;
            [Tooltip("On the door: where the breaker's name is written, read from +Z.")]
            public Transform breakerPlate;
            [Tooltip("The tag on the cable: where its number is written, read from +Z.")]
            public Transform cableTag;
        }

        [SerializeField] private Compartment[] compartments = new Compartment[0];
        [SerializeField] private Transform diagramSheet;
        [SerializeField] private Vector2 diagramSize;

        public IReadOnlyList<Compartment> Compartments => compartments;

        /// <summary>The middle of the paper on the instrument door; the diagram is read from +Z.</summary>
        public Transform DiagramSheet => diagramSheet;

        public Vector2 DiagramSize => diagramSize;

        public void Assemble(Compartment[] parts, Transform sheet, Vector2 sheetSize)
        {
            compartments = parts;
            diagramSheet = sheet;
            diagramSize = sheetSize;
        }
    }
}
