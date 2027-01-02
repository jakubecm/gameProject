using System.Collections.Generic;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The return-line gauges of the cooling plant's panel: two rows of six dials, one column per hall node, the node's north aisle above its
    /// south aisle. On the prefab's root, filled in by the model (<c>Props/Cooling/CoolingMeterPanel.cs</c>); the run sets the needles and
    /// writes the aisle under each dial.
    /// </summary>
    public class CoolingPanel : MonoBehaviour
    {
        [SerializeField] private AnalogGauge[] north = new AnalogGauge[0];
        [SerializeField] private AnalogGauge[] south = new AnalogGauge[0];

        /// <summary>The upper row, from the reader's left to right.</summary>
        public IReadOnlyList<AnalogGauge> North => north;

        /// <summary>The lower row, from the reader's left to right.</summary>
        public IReadOnlyList<AnalogGauge> South => south;

        public void Assemble(AnalogGauge[] upper, AnalogGauge[] lower)
        {
            north = upper;
            south = lower;
        }
    }
}
