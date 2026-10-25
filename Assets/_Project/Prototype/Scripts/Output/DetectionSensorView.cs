using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Sensor markers (stage 4): a small blue puck with its detection ring, blinking briefly on a detection. Keyed by sensor id.</summary>
    public sealed class DetectionSensorView : MonoBehaviour
    {
        sealed class Marker { public GameObject Root; public Renderer Puck; public LineRenderer Ring; }
        readonly Dictionary<int, Marker> markers = new Dictionary<int, Marker>();
        Material puckMaterial, blinkMaterial, ringMaterial;
        public int Count => markers.Count;
        public void Initialize()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            puckMaterial = new Material(lit) { name = "Sensor puck" }; puckMaterial.SetColor("_BaseColor", new Color(.25f, .55f, .95f));
            blinkMaterial = new Material(lit) { name = "Sensor blink" }; blinkMaterial.SetColor("_BaseColor", new Color(1f, .95f, .4f));
            ringMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Sensor ring" }; ringMaterial.SetColor("_BaseColor", new Color(.25f, .55f, .95f, .8f));
        }
        public void Present(SensorField field, float now, float lift)
        {
            var keep = new HashSet<int>();
            if (field != null) foreach (var sensor in field.Sensors)
            {
                keep.Add(sensor.Id);
                if (!markers.TryGetValue(sensor.Id, out var m))
                {
                    m = new Marker { Root = new GameObject("Sensor #" + sensor.Id) };
                    m.Root.transform.SetParent(transform, false);
                    m.Root.transform.localPosition = new Vector3(sensor.Position.x, lift, sensor.Position.y);
                    var puck = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(puck.GetComponent<Collider>());
                    puck.transform.SetParent(m.Root.transform, false); puck.transform.localScale = new Vector3(.12f, .02f, .12f); puck.transform.localPosition = new Vector3(0, .02f, 0);
                    m.Puck = puck.GetComponent<Renderer>(); m.Puck.sharedMaterial = puckMaterial;
                    var ring = new GameObject("Ring").AddComponent<LineRenderer>(); ring.transform.SetParent(m.Root.transform, false);
                    ring.useWorldSpace = false; ring.loop = true; ring.widthMultiplier = .012f; ring.sharedMaterial = ringMaterial; ring.positionCount = 40;
                    for (int i = 0; i < 40; i++) { float a = i / 40f * Mathf.PI * 2; ring.SetPosition(i, new Vector3(Mathf.Cos(a) * sensor.EnterRadius, .005f, Mathf.Sin(a) * sensor.EnterRadius)); }
                    m.Ring = ring; markers[sensor.Id] = m;
                }
                bool blink = now - sensor.LastDetectionTime < .6f && ((int)((now - sensor.LastDetectionTime) * 10) % 2 == 0);
                m.Puck.sharedMaterial = blink ? blinkMaterial : puckMaterial;
                m.Ring.widthMultiplier = blink ? .03f : .012f;
            }
            foreach (var id in new List<int>(markers.Keys)) if (!keep.Contains(id)) { if (markers[id].Root) Destroy(markers[id].Root); markers.Remove(id); }
        }
        public void Clear() { foreach (var m in markers.Values) if (m.Root) Destroy(m.Root); markers.Clear(); }
        void OnDestroy() { Clear(); foreach (var mat in new[] { puckMaterial, blinkMaterial, ringMaterial }) if (mat) Destroy(mat); }
    }
}
