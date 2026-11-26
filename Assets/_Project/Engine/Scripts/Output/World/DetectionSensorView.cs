using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Sensor markers (stage 4): the registered object's outline drawn exactly like an obstacle's, in blue; it turns
    /// yellow repeatedly while the mole stays inside the sensor. Keyed by sensor id. The detection radius is not drawn.
    /// </summary>
    public sealed class DetectionSensorView : MonoBehaviour
    {
        sealed class Marker
        {
            public GameObject Root;
            public LineRenderer Line;
        }

        readonly Dictionary<int, Marker> markers = new Dictionary<int, Marker>();
        Material sensorMaterial,
            blinkMaterial;
        Func<Vector2, Vector2[]> outlineAt;
        public int Count => markers.Count;

        /// <summary>Materials come from the board view (same shader as the obstacle lines); outlineAt is the depth input's measured footprint lookup.</summary>
        public void Initialize(BoardView board, Func<Vector2, Vector2[]> outlineAt)
        {
            sensorMaterial = board.LineMaterial(new Color(.25f, .55f, .95f));
            blinkMaterial = board.LineMaterial(new Color(1f, .9f, .25f));
            this.outlineAt = outlineAt;
        }

        public void Present(SensorField field, float now)
        {
            var keep = new HashSet<int>();
            if (field != null)
                foreach (var sensor in field.Sensors)
                {
                    keep.Add(sensor.Id);
                    if (!markers.TryGetValue(sensor.Id, out var m))
                    {
                        var root = BoardView.Polygon(
                            "Sensor #" + sensor.Id,
                            Array.Empty<Vector2>(),
                            sensorMaterial,
                            transform
                        );
                        m = new Marker { Root = root, Line = root.GetComponent<LineRenderer>() };
                        markers[sensor.Id] = m;
                    }
                    // The outline may be measured after registration (or never, on the PC): refresh it like the obstacles do.
                    BoardView.SetObjectOutline(m.Line, sensor.Position, outlineAt?.Invoke(sensor.Position));
                    // Use the simulation clock so pausing freezes the blink as well as movement.
                    // Occupancy also covers a sensor resynced after tracking resumes.
                    bool blink = sensor.Inside && Mathf.Repeat(now, .2f) < .1f;
                    m.Line.sharedMaterial = blink ? blinkMaterial : sensorMaterial;
                }
            foreach (var id in new List<int>(markers.Keys))
                if (!keep.Contains(id))
                {
                    if (markers[id].Root)
                        Destroy(markers[id].Root);
                    markers.Remove(id);
                }
        }

        public void Clear()
        {
            foreach (var m in markers.Values)
                if (m.Root)
                    Destroy(m.Root);
            markers.Clear();
        }

        void OnDestroy() => Clear(); // the materials belong to the board view
    }
}
