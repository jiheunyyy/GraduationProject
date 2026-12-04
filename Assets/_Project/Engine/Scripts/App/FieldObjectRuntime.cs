using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Owns object uses, cooldowns and queued-touch refunds for the current field.</summary>
    public sealed class FieldObjectRuntime
    {
        readonly Func<FieldObjectContext> context;
        readonly InteractiveObjectView view;
        readonly HuntInputQueue inputs;
        readonly Action<Vector2, AudioClip, int, float> play;
        readonly Action<Vector2> showRequest;
        readonly Func<UiText> text;
        readonly List<InteractiveObjectState> objectStates = new List<InteractiveObjectState>();
        readonly List<InteractiveObjectState> unconfirmedTouches = new List<InteractiveObjectState>();
        int blockedRevision = -1;
        public string LastObjectEvent { get; private set; } = "";
        public IReadOnlyList<InteractiveObjectState> States => objectStates;

        public FieldObjectRuntime(
            Func<FieldObjectContext> context,
            InteractiveObjectView view,
            HuntInputQueue inputs,
            Action<Vector2, AudioClip, int, float> play,
            Action<Vector2> showRequest,
            Func<UiText> text
        )
        {
            this.text = text;
            this.context = context;
            this.view = view;
            this.inputs = inputs;
            this.play = play;
            this.showRequest = showRequest;
        }

        public void Clear()
        {
            objectStates.Clear();
            unconfirmedTouches.Clear();
            blockedRevision = -1;
        }

        public void Reset()
        {
            var field = context();
            objectStates.Clear();
            unconfirmedTouches.Clear();
            blockedRevision = -1;
            if (field.Layout != null)
                for (int i = 0; i < field.Layout.Objects.Count; i++)
                    objectStates.Add(new InteractiveObjectState(field.Layout.DefinitionOf(i)));
            view.ResetClocks();
            Present(0);
        }

        /// <summary>Visibility and animation of the objects: also right after a toggle, a rebuild or a reset, with no simulation yet.</summary>
        public void Present(float dt)
        {
            var field = context();
            if (field.Layout != null && objectStates.Count == field.Layout.Objects.Count)
                view.Present(
                    objectStates,
                    dt,
                    ObjectActive,
                    field.Round?.Phase == RoundPhase.Playing && field.Round.Simulation.LureActive
                        ? (Vector2?)field.Round.Simulation.LureSourcePosition
                        : null
                );
        }

        /// <summary>A touched object (from TouchInputRouter): checks its state, then sends its stimulus into the input queue.</summary>
        public string TouchObject(int index, Vector2 screen)
        {
            var field = context();
            if (field.Layout == null || index < 0 || index >= field.Layout.Objects.Count || index >= objectStates.Count)
                return "없는 오브젝트";
            // Only a playing round reacts (the router already gates on this; a direct call must not spend a use for nothing).
            if (field.Round == null || field.Round.Phase != RoundPhase.Playing)
                return LastObjectEvent = "플레이 중이 아니라 반응 없음";
            if (!ObjectActive(index))
                return LastObjectEvent = "바이옴이 꺼져 있어 비활성";
            var placement = field.Layout.Objects[index];
            var definition = (InteractiveObjectAsset)field.Layout.DefinitionOf(index);
            var state = objectStates[index];
            var pose = field.Pose;
            var words = text().objects;
            if (field.TouchRange > 0 && Vector2.Distance(pose.Ground, placement.Position) > field.TouchRange)
                return ShowObjectFeedback(
                    index,
                    words.comeCloser,
                    $"{definition.Id}: 너무 멀어요 ({Vector2.Distance(pose.Ground, placement.Position):F1}m)"
                );
            if (!state.Touch(Time.realtimeSinceStartupAsDouble, field.RetapSeconds))
            {
                play(placement.Position, null, 0, definition.presentation.unavailableVolume);
                string message =
                    state.Status == InteractiveObjectStatus.Cooldown
                        ? string.Format(words.cooldown, Mathf.CeilToInt(state.CooldownRemaining))
                    : state.Status == InteractiveObjectStatus.Depleted ? words.depleted
                    : words.unavailable;
                return ShowObjectFeedback(index, message, $"{definition.Id}: {state.Status}");
            }
            var kind = definition.effect == InteractiveEffect.Lure ? HuntInputKind.LureAt : HuntInputKind.ScareAt;
            inputs.SubmitTracked(
                new HuntInput(
                    kind,
                    HuntInputSource.Object,
                    placement.Position,
                    pose,
                    Time.realtimeSinceStartupAsDouble,
                    definition.radius,
                    definition.lureDurationSeconds,
                    -1,
                    definition.lureDwellSeconds
                ),
                result =>
                {
                    if (!unconfirmedTouches.Remove(state))
                        return;
                    // A delivered sound spends a use even if the monster ignores it; only cancelled input is refunded.
                    if (result.Outcome == InputOutcome.Cancelled)
                    {
                        state.Refund();
                        Present(0);
                    }
                }
            );
            unconfirmedTouches.Add(state);
            play(placement.Position, definition.touchClip, 0, definition.presentation.touchVolume);
            // An omitted secondary sound is intentional (bell/snowman), not a request for a debug tone.
            if (definition.effectClip)
                play(placement.Position, definition.effectClip, 1, definition.presentation.effectVolume);
            showRequest(placement.Position);
            // The label says what the object does, not only that it was used (players asked what the objects are
            // for), one fact a line: what it does, how far it reaches, how many uses are left.
            return ShowObjectFeedback(
                index,
                (kind == HuntInputKind.LureAt ? words.lures : words.scares)
                    + "\n"
                    + string.Format(words.reach, definition.radius)
                    + (definition.usesPerRound > 0 ? "\n" + string.Format(words.usesLeft, state.UsesLeft) : ""),
                $"{definition.Id}: {kind} 반경 {definition.radius:F1}m"
            );
        }

        string ShowObjectFeedback(int index, string message, string diagnostic)
        {
            view.ShowFeedback(index, message);
            return LastObjectEvent = diagnostic;
        }

        public void Tick(float dt)
        {
            var field = context();
            if (field.Layout == null)
                return;
            if (field.Round?.Simulation == null)
            {
                Present(0);
                return;
            }
            // Same clock as the round: tracking loss, the material trial, a frozen game, diagnostics and obstacle placement all stop it.
            foreach (var state in objectStates)
                state.Tick(dt);
            // A real obstacle registered on top of an object blocks it; releasing that obstacle gives it back with its
            // remaining uses and cooldown (stage 1). Re-evaluated whenever the navigation's obstacle set changes.
            if (field.Round.Simulation.Navigation.Revision != blockedRevision)
            {
                blockedRevision = field.Round.Simulation.Navigation.Revision;
                var obstacles = field.Round.Simulation.Navigation.Obstacles;
                for (int i = 0; i < objectStates.Count; i++)
                {
                    bool covered = false;
                    foreach (var o in obstacles)
                        if (Vector2.Distance(o, field.Layout.Objects[i].Position) < field.ObstacleMargin)
                        {
                            covered = true;
                            break;
                        }
                    if (covered)
                        objectStates[i].Block();
                    else
                        objectStates[i].Unblock();
                }
            }
            Present(dt);
        }

        public int UsableObjects(InteractiveEffect effect)
        {
            var field = context();
            int n = 0;
            if (field.Layout == null)
                return 0;
            for (int i = 0; i < objectStates.Count; i++)
                if (
                    ObjectActive(i)
                    && field.Layout.Objects[i].Usable
                    && field.Layout.DefinitionOf(i).effect == effect
                    && objectStates[i].Status != InteractiveObjectStatus.Depleted
                    && objectStates[i].Status != InteractiveObjectStatus.Blocked
                )
                    n++;
            return n;
        }

        public bool ObjectActive(int index)
        {
            var field = context();
            return field.Layout != null
                && index >= 0
                && index < field.Layout.Objects.Count
                && (
                    field.BiomesEnabled
                    || field.Layout.Objects[index].FloorTag == null
                    || !field.Layout.Objects[index].FloorTag.StartsWith("biome:")
                );
        }

        public bool ObjectsUsable => context().Layout?.UsableWhere(ObjectActive) ?? false;
    }

    /// <summary>Current field inputs only; the runtime never reaches back into application or input adapters.</summary>
    public readonly struct FieldObjectContext
    {
        public readonly InteractiveObjectLayout Layout;
        public readonly HuntRound Round;
        public readonly PlayerPose Pose;
        public readonly bool BiomesEnabled;
        public readonly float TouchRange,
            RetapSeconds,
            ObstacleMargin;

        public FieldObjectContext(
            InteractiveObjectLayout layout,
            HuntRound round,
            PlayerPose pose,
            bool biomesEnabled,
            float touchRange,
            float retapSeconds,
            float obstacleMargin
        )
        {
            Layout = layout;
            Round = round;
            Pose = pose;
            BiomesEnabled = biomesEnabled;
            TouchRange = touchRange;
            RetapSeconds = retapSeconds;
            ObstacleMargin = obstacleMargin;
        }
    }
}
