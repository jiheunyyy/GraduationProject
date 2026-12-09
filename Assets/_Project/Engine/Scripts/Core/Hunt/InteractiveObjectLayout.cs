using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Placement parameters (plan stage 4), copied from GameSettings so the spawner is testable.</summary>
    public struct InteractiveObjectSettings
    {
        public float AreaPerObject,
            DoublePatchArea,
            HoleMargin,
            Spacing,
            ObstacleMargin;
        public float HoleVisualRadius;
        public float RouteNear,
            RouteFull,
            RouteBand;
        public int Maximum;
        public static InteractiveObjectSettings Default =>
            new InteractiveObjectSettings
            {
                AreaPerObject = 2,
                DoublePatchArea = .8f,
                HoleMargin = .5f,
                HoleVisualRadius = .1f,
                Spacing = .8f,
                ObstacleMargin = .6f,
                RouteNear = .2f,
                RouteFull = .5f,
                RouteBand = .8f,
                Maximum = 8,
            };
    }

    /// <summary>One placed object: immutable. Runtime state lives in InteractiveObjectState.</summary>
    public sealed class InteractiveObjectPlacement
    {
        public readonly Vector2 Position;
        public readonly int Definition;
        public readonly string FloorTag;

        /// <summary>The effect radius reaches at least one burrow-to-burrow route: the object can actually do something.</summary>
        public readonly bool Usable;

        public InteractiveObjectPlacement(Vector2 position, int definition, string floorTag, bool usable)
        {
            Position = position;
            Definition = definition;
            FloorTag = floorTag;
            Usable = usable;
        }
    }

    public sealed class InteractiveObjectLayout
    {
        public readonly IReadOnlyList<InteractiveObjectPlacement> Objects;
        public readonly IReadOnlyList<InteractiveObjectDefinition> Definitions;
        public readonly int Seed;
        public readonly string Summary;

        /// <summary>At least one usable scare and one usable lure: a touch-only round can be played.</summary>
        public readonly bool Usable;

        public InteractiveObjectLayout(
            List<InteractiveObjectPlacement> objects,
            IReadOnlyList<InteractiveObjectDefinition> definitions,
            int seed,
            string summary
        )
        {
            Objects = (objects ?? new List<InteractiveObjectPlacement>()).AsReadOnly();
            Definitions = definitions;
            Seed = seed;
            Summary = summary ?? "";
            bool scare = false,
                lure = false;
            foreach (var o in Objects)
            {
                if (
                    !o.Usable
                    || definitions == null
                    || o.Definition < 0
                    || o.Definition >= definitions.Count
                    || definitions[o.Definition] == null
                )
                    continue;
                if (definitions[o.Definition].effect == InteractiveEffect.Scare)
                    scare = true;
                else if (definitions[o.Definition].effect == InteractiveEffect.Lure)
                    lure = true;
            }
            Usable = scare && lure;
        }

        /// <summary>Usable again, counting only the objects the filter accepts (biomes off = biome objects inactive).</summary>
        public bool UsableWhere(Func<int, bool> active)
        {
            bool scare = false,
                lure = false;
            for (int i = 0; i < Objects.Count; i++)
            {
                var d = DefinitionOf(i);
                if (d == null || !Objects[i].Usable || active != null && !active(i))
                    continue;
                if (d.effect == InteractiveEffect.Scare)
                    scare = true;
                else if (d.effect == InteractiveEffect.Lure)
                    lure = true;
            }
            return scare && lure;
        }

        public InteractiveObjectDefinition DefinitionOf(int index) =>
            index < 0 || index >= Objects.Count || Definitions == null ? null : Definitions[Objects[index].Definition];

        public int Count(InteractiveEffect effect)
        {
            int n = 0;
            foreach (var o in Objects)
            {
                var d = Definitions?[o.Definition];
                if (d != null && d.effect == effect)
                    n++;
            }
            return n;
        }
    }

    public enum InteractiveObjectStatus
    {
        Ready,
        Cooldown,
        Depleted,
        Blocked,
    }

    /// <summary>Per-object runtime state. Reset at Restart; a Blocked object stays blocked for the round.</summary>
    public sealed class InteractiveObjectState
    {
        public InteractiveObjectStatus Status { get; private set; } = InteractiveObjectStatus.Ready;
        public float CooldownRemaining { get; private set; }
        public int UsesLeft { get; private set; }
        public int Uses { get; private set; }
        public double LastTouch { get; private set; } = double.NegativeInfinity;
        readonly InteractiveObjectDefinition definition;

        public InteractiveObjectState(InteractiveObjectDefinition definition)
        {
            this.definition = definition;
            Reset();
        }

        public void Reset()
        {
            Status = InteractiveObjectStatus.Ready;
            CooldownRemaining = 0;
            Uses = 0;
            LastTouch = double.NegativeInfinity;
            UsesLeft = definition != null && definition.usesPerRound > 0 ? definition.usesPerRound : int.MaxValue;
        }

        /// <summary>True when the touch counts (Ready and not a re-tap); starts the cooldown and spends one use.</summary>
        public bool Touch(double now, float retapSeconds)
        {
            if (Status != InteractiveObjectStatus.Ready || now - LastTouch < retapSeconds)
                return false;
            LastTouch = now;
            Uses++;
            if (UsesLeft != int.MaxValue)
                UsesLeft--;
            if (UsesLeft <= 0)
                Status = InteractiveObjectStatus.Depleted;
            else if (definition != null && definition.cooldownSeconds > 0)
            {
                Status = InteractiveObjectStatus.Cooldown;
                CooldownRemaining = definition.cooldownSeconds;
            }
            return true;
        }

        /// <summary>
        /// The touch's stimulus never reached the round (the input queue was dropped before it was read): the use
        /// comes back and the cooldown it started is cancelled. A blocked object stays blocked; a cooldown from an
        /// earlier, delivered touch is not restored because Touch only succeeds on a Ready object.
        /// </summary>
        public void Refund()
        {
            if (Uses <= 0)
                return;
            Uses--;
            if (UsesLeft != int.MaxValue)
                UsesLeft++;
            CooldownRemaining = 0;
            LastTouch = double.NegativeInfinity;
            if (Status != InteractiveObjectStatus.Blocked)
                Status = InteractiveObjectStatus.Ready;
        }

        public void Tick(float seconds)
        {
            // The cooldown keeps running while blocked, so unblocking never refunds time (plan decision 9).
            if (Status != InteractiveObjectStatus.Cooldown && Status != InteractiveObjectStatus.Blocked)
                return;
            CooldownRemaining = Mathf.Max(0, CooldownRemaining - seconds);
            if (Status == InteractiveObjectStatus.Cooldown && CooldownRemaining <= 0)
                Status = InteractiveObjectStatus.Ready;
        }

        /// <summary>A real obstacle was registered on top of it: unusable for the rest of the round, distinct from Depleted.</summary>
        public void Block()
        {
            if (Status != InteractiveObjectStatus.Depleted)
                Status = InteractiveObjectStatus.Blocked;
        }

        /// <summary>The obstacle on it was released: back to what the remaining uses and cooldown say, never a refill.</summary>
        public void Unblock()
        {
            if (Status != InteractiveObjectStatus.Blocked)
                return;
            Status =
                UsesLeft <= 0 ? InteractiveObjectStatus.Depleted
                : CooldownRemaining > 0 ? InteractiveObjectStatus.Cooldown
                : InteractiveObjectStatus.Ready;
        }
    }

    /// <summary>Food follows the accepted lure's lifetime, with a short drop for an unaccepted touch.</summary>
    public sealed class ObjectFoodVisibility
    {
        int seenUses;
        bool followed,
            finished;

        public bool Update(int uses, float age, bool luring, float idleLifetime)
        {
            if (uses != seenUses)
            {
                seenUses = uses;
                followed = finished = false;
            }
            if (luring)
                followed = true;
            else if (followed)
                finished = true;
            // Unaccepted touches still show their brief drop animation. Accepted lures own the lifetime.
            return uses > 0 && !finished && (luring || age < idleLifetime);
        }

        public void Reset()
        {
            seenUses = 0;
            followed = finished = false;
        }
    }

    /// <summary>Per-object animation clock: restarts on each new use and counts gameplay seconds.</summary>
    public sealed class ObjectAnimationClock
    {
        public const float Idle = 100;
        public float Age { get; private set; } = Idle;
        int seenUses;

        public void Reset()
        {
            Age = Idle;
            seenUses = 0;
        }

        public float Update(int uses, float deltaSeconds)
        {
            if (uses > seenUses)
            {
                seenUses = uses;
                Age = 0;
            }
            else if (uses == 0)
            {
                seenUses = 0;
                Age = Idle;
            }
            else
                Age += Mathf.Max(0, deltaSeconds);
            return Age;
        }
    }
}
