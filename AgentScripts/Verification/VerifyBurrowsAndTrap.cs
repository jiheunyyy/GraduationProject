using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using MoleHunt.TrackA;

public static class VerifyBurrowsAndTrap
{
    public static object TrapFacing()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A running");
        var camera = game.playerCamera.transform;
        var originalPosition = camera.position;
        try
        {
            game.Restart(25);
            for (int i = 0; i < 8; i++)
            {
                int hole = i % 2;
                var direction = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                camera.position = game.holes[hole].position + direction * 2 + Vector3.up;
                game.Simulation.PlaceTrap(hole, 10);
                game.SendMessage("Update");
                var front = game.trapMarker.TransformDirection(new Vector3(-1, 0, -1).normalized);
                Check(Vector3.Dot(front, direction) > .999f, "Trap opening faces player at " + i * 45);
                var rotation = game.trapMarker.rotation;
                camera.position += Vector3.right;
                game.SendMessage("Update");
                Check(Quaternion.Angle(rotation, game.trapMarker.rotation) < .01f, "Placed trap keeps its rotation");
            }
            return new { passed = true, directions = 8 };
        }
        finally { camera.position = originalPosition; game.Restart(25); }
    }

    public static object TrapClearance()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A running");
        float timeScale = Time.timeScale;
        Time.timeScale = 0;
        float minimum = float.PositiveInfinity;
        try
        {
            for (int seed = 0; seed < 50; seed++)
            {
                game.Restart(seed);
                for (int index = 0; index < game.holes.Length; index++)
                {
                    game.Simulation.PlaceTrap(index, 10);
                    game.SendMessage("Update");
                    var bounds = game.trapMarker.GetComponentInChildren<Renderer>().bounds;
                    foreach (var hole in game.holes)
                    {
                        if (hole == game.holes[index]) continue;
                        float dx = Mathf.Max(bounds.min.x-hole.position.x,0,hole.position.x-bounds.max.x);
                        float dz = Mathf.Max(bounds.min.z-hole.position.z,0,hole.position.z-bounds.max.z);
                        float gap = Mathf.Sqrt(dx*dx+dz*dz)-.375f;
                        minimum = Mathf.Min(minimum,gap);
                        Check(gap >= .015f, "Trap/rim clearance seed " + seed + " hole " + index);
                    }
                }
            }
            return new { placements = 300, minimumClearance = minimum };
        }
        finally { game.Restart(25); Time.timeScale = timeScale; }
    }
    static void Check(bool condition, string text) { if (!condition) throw new Exception(text); Debug.Log("SOIL PASS: " + text); }
    public static async Task<object> Live()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A running");
        int frame = Time.frameCount;
        await Task.Delay(120);
        Check(Time.frameCount > frame, "Frames advance");
        game.Restart(25);
        Check(game.holeSoil.Length == 6 && game.holeSoil.All(s => s && s.soilPieces.Length == 8), "Six holes retain eight soil sections each");
        game.enabled = false;
        float previousScale = Time.timeScale;
        Time.timeScale = 0;
        try
        {
            for (int i = 0; i < 10000 && game.Simulation.Arrivals == 0; i++) game.Simulation.Tick(.025f);
            int index = game.Simulation.CurrentHole;
            var soil = game.holeSoil[index];
            var rim = soil.GetComponentsInChildren<Transform>().Single(t => t.name == "RedRim");
            var rimPosition = rim.position; var rimRotation = rim.rotation;
            var rest = soil.soilPieces.Select(p => p.localPosition).ToArray();
            var camera = game.playerCamera;
            camera.GetComponent<DesktopExplorer>().enabled = false;
            camera.transform.position = game.holes[index].position + new Vector3(1.15f,1.05f,1.35f);
            camera.transform.LookAt(game.holes[index].position + Vector3.up * .2f);
            game.SendMessage("Update");
            Capture(camera,"closed");
            bool moved = false, fullyOpen = false, restored = false;
            for (int i = 0; i < 300; i++)
            {
                game.Simulation.Tick(.025f);
                game.SendMessage("Update");
                if (!moved && game.Simulation.Emergence > .15f && game.Simulation.Emergence < .8f)
                {
                    Check(soil.soilPieces.Select((p,n) => Vector3.Distance(p.localPosition, rest[n])).Max() < .0001f, "Soil stays fixed during emergence");
                    Capture(camera,"opening"); moved = true;
                }
                if (!fullyOpen && game.Simulation.Emergence > .99f)
                {
                    Check(soil.soilPieces.All(p => p.gameObject.activeSelf), "Soil remains visible beneath the surfaced mole");
                    Check(game.holeSoil.Where((s,n) => n != index).All(s => s.Opening == 0), "Other holes remain covered");
                    Capture(camera,"surfaced"); fullyOpen = true;
                }
                if (fullyOpen && game.Simulation.Moving)
                {
                    Check(soil.soilPieces.All(p => p.gameObject.activeSelf), "Soil covers hole after retreat");
                    Check(soil.soilPieces.Select((p,n) => Vector3.Distance(p.localPosition, rest[n])).Max() < .0001f, "Soil returns exactly to its original surface");
                    restored = true; break;
                }
            }
            Check(moved && fullyOpen && restored, "Full simulation emergence and retreat cycle");
            Check(rim.position == rimPosition && rim.rotation == rimRotation, "Red rim remains fixed");
            Physics.SyncTransforms();
            Check(Physics.Raycast(game.holes[index].position + Vector3.up * 2,Vector3.down,out var hit,3) && hit.collider.GetComponent<HoleTarget>(), "Hole selection collider remains reachable");
            game.Restart(44);
            Check(game.holeSoil.All(s => s.Opening == 0 && s.dust.particleCount == 0), "Restart closes soil and clears dust");
            return new { passed = true, captures = ".utmp/burrows-closed.png, burrows-opening.png, burrows-surfaced.png" };
        }
        finally { Time.timeScale = previousScale; game.enabled = true; }
    }
    static void Capture(Camera camera, string name)
    {
        var old = camera.targetTexture; var active = RenderTexture.active;
        var target = new RenderTexture(1000,700,24);
        var image = new Texture2D(1000,700,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,1000,700),0,0); image.Apply();
            File.WriteAllBytes(".utmp/burrows-" + name + ".png", image.EncodeToPNG());
        }
        finally { camera.targetTexture = old; RenderTexture.active = active; target.Release(); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(image); }
    }

    /// <summary>Track A Play mode: trap placement, single mesh, no raycast obstruction, rim clearance and expiry.</summary>
    public static async Task<object> TrapLive()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!Application.isPlaying || !game) throw new Exception("Enter Track A Play mode.");
        int frames = Time.frameCount;
        game.Restart(25);
        int hole = (game.Simulation.CurrentHole + 1) % game.holes.Length;
        game.Simulation.PlaceTrap(hole, .8f);
        await Task.Delay(150);
        if (Time.frameCount <= frames || !game.trapMarker.gameObject.activeSelf) throw new Exception("Trap did not appear.");
        if (Vector3.Distance(game.trapMarker.position, game.holes[hole].position + Vector3.up * .16f) > .001f)
            throw new Exception("Trap is not positioned at the selected hole.");
        if (game.trapMarker.GetComponentsInChildren<MeshRenderer>().Length != 1 || game.trapMarker.GetComponentsInChildren<Collider>().Length != 0)
            throw new Exception("Trap must contain only the selected mesh and must not block hole selection.");
        var bounds = game.trapMarker.GetComponentInChildren<MeshRenderer>().bounds;
        var holePosition = game.holes[hole].position;
        float dx = Mathf.Max(bounds.min.x - holePosition.x, 0, holePosition.x - bounds.max.x);
        float dz = Mathf.Max(bounds.min.z - holePosition.z, 0, holePosition.z - bounds.max.z);
        if (dx > .001f || dz > .001f) throw new Exception("Raised trap must cover the selected hole.");
        var filter = game.trapMarker.GetComponentInChildren<MeshFilter>();
        foreach (var vertex in filter.sharedMesh.vertices)
        {
            var world = filter.transform.TransformPoint(vertex);
            if (world.y > holePosition.y + .105f) continue;
            if (new Vector2(world.x - holePosition.x, world.z - holePosition.z).magnitude < .4f)
                throw new Exception("Trap base intersects the burrow rim.");
        }
        await Task.Delay(1000);
        if (game.trapMarker.gameObject.activeSelf) throw new Exception("Expired trap remained visible.");
        return new { passed = true, frames = Time.frameCount - frames, checks = "placement, selected mesh only, no raycast obstruction, expiry" };
    }

    /// <summary>Track A Play mode: close-up of a placed trap for screenshots (disables the game afterwards).</summary>
    public static async Task<object> TrapPreview()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!Application.isPlaying || !game) throw new Exception("Enter Track A Play mode.");
        game.Restart(25);
        int hole = (game.Simulation.CurrentHole + 1) % game.holes.Length;
        game.Simulation.PlaceTrap(hole, 60);
        game.playerCamera.GetComponent<DesktopExplorer>().enabled = false;
        var position = game.holes[hole].position;
        game.playerCamera.transform.position = position + new Vector3(-1.6f, 1.2f, 1.6f);
        game.playerCamera.transform.LookAt(position + Vector3.up * .45f);
        await Task.Delay(100);
        game.enabled = false;
        return new { visible = game.trapMarker.gameObject.activeSelf, hole };
    }
}
