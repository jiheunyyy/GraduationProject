using System.Collections.Generic;
using UnityEngine;
using MoleHunt.Prototype.Core;
namespace MoleHunt.Prototype
{
    /// <summary>Owns object uses, cooldowns and queued-touch refunds for the current field.</summary>
    public sealed class FieldObjectRuntime
    {
        readonly PrototypeBootstrap app;
        readonly List<InteractiveObjectState> objectStates = new List<InteractiveObjectState>();
        readonly List<InteractiveObjectState> unconfirmedTouches = new List<InteractiveObjectState>();
        int blockedRevision = -1;
        public string LastObjectEvent { get; private set; } = "";
        public IReadOnlyList<InteractiveObjectState> States => objectStates;
        public FieldObjectRuntime(PrototypeBootstrap app) { this.app = app; }
        public void Clear() { objectStates.Clear(); unconfirmedTouches.Clear(); blockedRevision = -1; }
        public void ConfirmTouches() => unconfirmedTouches.Clear();
        public void Reset()
        {
            objectStates.Clear(); unconfirmedTouches.Clear(); blockedRevision = -1;
            if (app.Objects != null) for (int i = 0; i < app.Objects.Objects.Count; i++) objectStates.Add(new InteractiveObjectState(app.Objects.DefinitionOf(i)));
            app.ObjectView.ResetClocks(); Present(0);
        }
        /// <summary>Visibility and animation of the objects: also right after a toggle, a rebuild or a reset, with no simulation yet.</summary>
        public void Present(float dt)
        {
            if (app.Objects != null && objectStates.Count == app.Objects.Objects.Count)
                app.ObjectView.Present(objectStates, dt, ObjectActive,
                    app.Round?.Phase == RoundPhase.Playing && app.Simulation.LureActive ? (Vector2?)app.Simulation.LureSourcePosition : null);
        }
        /// <summary>A touched object (from TouchInputRouter): checks its state, then sends its stimulus into the input queue.</summary>
        public string TouchObject(int index, Vector2 screen)
        {
            if (app.Objects == null || index < 0 || index >= app.Objects.Objects.Count || index >= objectStates.Count) return "없는 오브젝트";
            // Only a playing round reacts (the router already gates on this; a direct call must not spend a use for nothing).
            if (app.Round == null || app.Round.Phase != RoundPhase.Playing) return LastObjectEvent = "플레이 중이 아니라 반응 없음";
            if (!ObjectActive(index)) return LastObjectEvent = "바이옴이 꺼져 있어 비활성";
            var placement = app.Objects.Objects[index]; var definition = app.Objects.DefinitionOf(index); var state = objectStates[index];
            var pose = app.Desktop ? app.desktopInput.Pose : app.arInput.Pose;
            if (app.settings.objectTouchRange > 0 && Vector2.Distance(pose.Ground, placement.Position) > app.settings.objectTouchRange)
                return ShowObjectFeedback(index, "조금 더 가까이 와 주세요", $"{definition.Id}: 너무 멀어요 ({Vector2.Distance(pose.Ground, placement.Position):F1}m)");
            if (!state.Touch(Time.realtimeSinceStartupAsDouble, app.settings.objectRetapSeconds))
            {
                app.audioOutput.PlayAt(app.Frame, placement.Position, null, 0, .25f);
                string message = state.Status == InteractiveObjectStatus.Cooldown ? $"{Mathf.CeilToInt(state.CooldownRemaining)}초 뒤 사용 가능"
                    : state.Status == InteractiveObjectStatus.Depleted ? "모두 사용했어요" : "지금은 사용할 수 없어요";
                return ShowObjectFeedback(index, message, $"{definition.Id}: {state.Status}");
            }
            var kind = definition.effect == InteractiveEffect.Lure ? PrototypeInputKind.LureAt : PrototypeInputKind.ScareAt;
            app.Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Object, placement.Position, pose, Time.realtimeSinceStartupAsDouble, definition.radius, definition.lureDurationSeconds, -1, definition.lureDwellSeconds));
            unconfirmedTouches.Add(state);
            app.audioOutput.PlayAt(app.Frame, placement.Position, definition.touchClip, 0);
            // An omitted secondary sound is intentional (bell/snowman), not a request for a debug tone.
            if (definition.effectClip) app.audioOutput.PlayAt(app.Frame, placement.Position, definition.effectClip, 1);
            app.boardView.ShowRequest(placement.Position);
            return ShowObjectFeedback(index, definition.usesPerRound > 0 ? $"사용했어요 · 남은 횟수 {state.UsesLeft}회" : "사용했어요",
                $"{definition.Id}: {kind} 반경 {definition.radius:F1}m");
        }
        string ShowObjectFeedback(int index, string message, string diagnostic)
        { app.ObjectView.ShowFeedback(index, message); return LastObjectEvent = diagnostic; }
        public void Tick(bool roundTicked)
        {
            if (app.Objects == null) return;
            if (app.Simulation == null) { Present(0); return; }
            // Same clock as the round: tracking loss, the material trial, a frozen game, diagnostics and obstacle placement all stop it.
            float dt = roundTicked && !app.GameplayPaused ? Time.deltaTime : 0;
            foreach (var state in objectStates) state.Tick(dt);
            // A real obstacle registered on top of an object blocks it; releasing that obstacle gives it back with its
            // remaining uses and cooldown (stage 1). Re-evaluated whenever the navigation's obstacle set changes.
            if (app.Simulation.Navigation.Revision != blockedRevision)
            {
                blockedRevision = app.Simulation.Navigation.Revision;
                var obstacles = app.Simulation.Navigation.Obstacles;
                for (int i = 0; i < objectStates.Count; i++)
                {
                    bool covered = false;
                    foreach (var o in obstacles) if (Vector2.Distance(o, app.Objects.Objects[i].Position) < app.settings.objectObstacleMargin) { covered = true; break; }
                    if (covered) objectStates[i].Block(); else objectStates[i].Unblock();
                }
            }
            Present(dt);
        }
        public int UsableObjects(InteractiveEffect effect)
        {
            int n = 0;
            if (app.Objects == null) return 0;
            for (int i = 0; i < objectStates.Count; i++)
                if (ObjectActive(i) && app.Objects.Objects[i].Usable && app.Objects.DefinitionOf(i).effect == effect && objectStates[i].Status != InteractiveObjectStatus.Depleted && objectStates[i].Status != InteractiveObjectStatus.Blocked) n++;
            return n;
        }
        public void Refund(string reason)
        {
            if (unconfirmedTouches.Count == 0) return;
            foreach (var state in unconfirmedTouches) state.Refund();
            Debug.Log($"[Object] {unconfirmedTouches.Count} touch(es) refunded · {reason}");
            unconfirmedTouches.Clear(); Present(0);
        }
        public bool ObjectActive(int index) => app.Objects != null && index >= 0 && index < app.Objects.Objects.Count
            && (app.BiomesEnabled || app.Objects.Objects[index].FloorTag == null || !app.Objects.Objects[index].FloorTag.StartsWith("biome:"));
        public bool ObjectsUsable => app.Objects != null && app.Objects.UsableWhere(ObjectActive);
    }
}
