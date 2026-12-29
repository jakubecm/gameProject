using System;
using System.Collections.Generic;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The parts of the cross-connect cabinet that the run uses: its glass door and the jumpers of its patch field. On the prefab's root,
    /// filled in by the model (<c>Props/Fibre/CrossConnectCabinetPatch.cs</c>).
    /// </summary>
    public class PatchCabinet : MonoBehaviour
    {
        /// <summary>Where a pulled cord hangs, from its place.</summary>
        private static readonly Vector3 Hanging = new Vector3(0f, -0.04f, 0.022f);

        [Serializable]
        public class Jumper
        {
            public Transform root;
            public Transform cord;
            public Renderer led;
            public BoxCollider hit;
            [Tooltip("Where its number is written, read from +Z.")]
            public Transform label;
        }

        [SerializeField] private CabinetDoor door;
        [SerializeField] private Jumper[] jumpers = new Jumper[0];
        [SerializeField] private Material lit;
        [SerializeField] private Material dark;

        public CabinetDoor Door => door;

        public IReadOnlyList<Jumper> Jumpers => jumpers;

        public void Assemble(CabinetDoor glass, Jumper[] field, Material litLed, Material darkLed)
        {
            door = glass;
            jumpers = field;
            lit = litLed;
            dark = darkLed;
        }

        /// <summary>True while the jumper's LED glows.</summary>
        public bool IsLit(int jumper) => jumpers[jumper].led.sharedMaterial == lit;

        public void SetLed(int jumper, bool on)
        {
            var material = on ? lit : dark;
            if (jumpers[jumper].led.sharedMaterial != material) jumpers[jumper].led.sharedMaterial = material;
        }

        /// <summary>A pulled jumper's cord hangs out of its adapters.</summary>
        public void SetPulled(int jumper, bool pulled) => jumpers[jumper].cord.localPosition = pulled ? Hanging : Vector3.zero;
    }
}
