using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum FingerBend
    {
        Unknown,
        Extended,
        Folded,
    }

    public readonly struct HandPoseReading
    {
        public readonly HandSign Sign;
        public readonly FingerBend Index,
            Middle,
            Ring,
            Little;
        public bool AllFingersKnown =>
            Index != FingerBend.Unknown
            && Middle != FingerBend.Unknown
            && Ring != FingerBend.Unknown
            && Little != FingerBend.Unknown;

        public HandPoseReading(HandSign sign, FingerBend index, FingerBend middle, FingerBend ring, FingerBend little)
        {
            Sign = sign;
            Index = index;
            Middle = middle;
            Ring = ring;
            Little = little;
        }
    }

    /// <summary>
    /// Rock, paper or scissors from the hand's 21 joints (MediaPipe's order), with no camera or library dependency.
    /// A finger is straight or folded by the angle between its first bone and the rest of it, measured in 3D, so the
    /// answer does not depend on which side of the hand the camera sees or how the hand is turned.
    /// One finger that cannot be told either way is tolerated: seen from behind the hand with one camera, the depth
    /// of a fingertip is often unsure, and asking for four certain fingers left most open hands unread.
    /// </summary>
    public static class HandPoseClassifier
    {
        const int Wrist = 0,
            ThumbTip = 4,
            Index = 5,
            Middle = 9,
            Ring = 13,
            Little = 17;

        /// <param name="world">21 joints in one metric scale on all axes (MediaPipe world landmarks), or null.</param>
        /// <param name="image">21 joints in image pixels, used for an open hand when the depth says nothing, or null.</param>
        public static HandSign Classify(IReadOnlyList<Vector3> world, IReadOnlyList<Vector2> image = null) =>
            Read(world, image).Sign;

        public static HandPoseReading Read(IReadOnlyList<Vector3> world, IReadOnlyList<Vector2> image = null)
        {
            var pose = world != null && world.Count == 21 ? FromWorld(world) : default;
            if (pose.Sign == HandSign.None && image != null && image.Count == 21 && FlatPaper(image))
                return new HandPoseReading(
                    HandSign.Paper,
                    FingerBend.Extended,
                    FingerBend.Extended,
                    FingerBend.Extended,
                    FingerBend.Extended
                );
            return pose;
        }

        static FingerBend Finger(IReadOnlyList<Vector3> p, int knuckle)
        {
            var first = p[knuckle + 1] - p[knuckle];
            var rest = p[knuckle + 3] - p[knuckle + 1];
            if (first.sqrMagnitude < .000001f || rest.sqrMagnitude < .000001f)
                return FingerBend.Unknown;
            float straight = Vector3.Dot(first.normalized, rest.normalized);
            // How much farther from the wrist the tip is than the middle joint: a folded finger comes back.
            float reach = Vector3.Distance(p[knuckle + 3], p[Wrist]) - Vector3.Distance(p[knuckle + 1], p[Wrist]);
            if (straight > .78f && reach > first.magnitude * .35f)
                return FingerBend.Extended;
            if (straight < .35f && reach < first.magnitude * .2f)
                return FingerBend.Folded;
            return FingerBend.Unknown;
        }

        static HandPoseReading FromWorld(IReadOnlyList<Vector3> p)
        {
            var index = Finger(p, Index);
            var middle = Finger(p, Middle);
            var ring = Finger(p, Ring);
            var little = Finger(p, Little);
            int Count(FingerBend bend) =>
                (index == bend ? 1 : 0) + (middle == bend ? 1 : 0) + (ring == bend ? 1 : 0) + (little == bend ? 1 : 0);
            HandPoseReading Reading(HandSign sign) => new HandPoseReading(sign, index, middle, ring, little);
            int straight = Count(FingerBend.Extended),
                folded = Count(FingerBend.Folded);
            // Paper: the four fingers out. Rock: the four fingers in, wherever the thumb is.
            if (straight >= 3 && folded == 0)
                return Reading(HandSign.Paper);
            if (folded >= 3 && straight == 0)
                return Reading(HandSign.Rock);
            // Scissors: two fingers out and the last two in (neither of them out, one of them surely in).
            bool lastTwoIn =
                ring != FingerBend.Extended
                && little != FingerBend.Extended
                && (ring == FingerBend.Folded || little == FingerBend.Folded);
            if (!lastTwoIn || index != FingerBend.Extended)
                return Reading(HandSign.None);
            // Index and middle (a V), or thumb and index with the middle finger in.
            if (middle == FingerBend.Extended)
                return Reading(HandSign.Scissors);
            float palm = Vector3.Distance(p[Index], p[Little]);
            bool thumbOut = palm > .000001f && Vector3.Distance(p[ThumbTip], p[Little]) > palm * 1.6f;
            return Reading(middle == FingerBend.Folded && thumbOut ? HandSign.Scissors : HandSign.None);
        }

        // For a hand held flat towards the camera the picture shows four straight fingers clearly even when the
        // single-camera estimate of their depth is poor.
        static bool FlatPaper(IReadOnlyList<Vector2> p)
        {
            for (int finger = Index; finger <= Little; finger += 4)
            {
                var first = p[finger + 1] - p[finger];
                var rest = p[finger + 3] - p[finger + 1];
                float reach = Vector2.Distance(p[finger + 3], p[Wrist]) - Vector2.Distance(p[finger + 1], p[Wrist]);
                if (
                    !(
                        first.magnitude >= 2
                        && rest.magnitude >= 2
                        && Vector2.Dot(first.normalized, rest.normalized) >= .8f
                        && reach >= first.magnitude * .4f
                    )
                )
                    return false;
            }
            return true;
        }
    }
}
