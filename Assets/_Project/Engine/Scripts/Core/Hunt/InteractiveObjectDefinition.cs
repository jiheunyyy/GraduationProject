using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>What touching an object does to the monster: drive it away or draw it in.</summary>
    public enum InteractiveEffect
    {
        Scare,
        Lure,
    }

    /// <summary>Shared touch animations: a model picks one instead of shipping its own clips.</summary>
    public enum InteractiveAnimation
    {
        Topple,
        Jump,
        DropFruit,
        SpillFood,
        Ring,
        Wobble,
    }

    /// <summary>
    /// A touchable object kind as the rules see it (plan stage 4): what it does, how far and how often, where it may
    /// stand and how much floor it takes. Its model, sounds and motion are no rule: the engine's asset type adds
    /// them, and the content is saved as that type. New scare/lure variants are assets + prefabs only; a new effect
    /// needs code. Floor tags: "real:&lt;FloorMaterial&gt;" or "biome:&lt;id&gt;"; empty = anywhere outside biome patches.
    /// </summary>
    public class InteractiveObjectDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public InteractiveEffect effect = InteractiveEffect.Scare;
        public InteractiveAnimation animation = InteractiveAnimation.Topple;

        [Min(.1f)]
        public float foodScale = 1;

        [Tooltip("효과 반경(m): 이 안의 두더지만 반응")]
        [Min(.1f)]
        public float radius = 1f;

        [Tooltip("터치 뒤 다시 쓸 수 있을 때까지(초)")]
        [Min(0)]
        public float cooldownSeconds = 8f;

        [Tooltip("라운드당 사용 횟수. 0이면 무제한")]
        [Min(0)]
        public int usesPerRound = 3;

        [Tooltip("끌기 이동 제한 시간(초). 0이면 도착할 때까지 유인하며, 양수이면 시간이 지나면 포기한다")]
        [Min(0)]
        public float lureDurationSeconds = 0f;

        [Tooltip("끌기 도착 뒤 오브젝트 앞에 머무는 시간(초). 머문 뒤 다시 평소처럼 굴을 고른다")]
        [Min(0)]
        public float lureDwellSeconds = HuntInput.DefaultLureDwellSeconds;

        [Tooltip("배치 가능한 바닥 태그. 비어 있으면 바이옴 밖 어디든.")]
        public string[] floorTags;

        [Min(0)]
        public float weight = 1;

        [Tooltip("모델 높이(m). 임시 도형과 연출 크기에 쓴다.")]
        [Min(.05f)]
        public float height = .2f;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public bool IsCommon => floorTags == null || floorTags.Length == 0;

        public bool Allows(string tag)
        {
            if (IsCommon)
                return tag != null && tag.StartsWith("real:");
            foreach (var t in floorTags)
                if (t == tag)
                    return true;
            return false;
        }

        public bool BiomeOnly
        {
            get
            {
                if (IsCommon)
                    return false;
                foreach (var t in floorTags)
                    if (!t.StartsWith("biome:"))
                        return false;
                return true;
            }
        }

        /// <summary>
        /// How far the object's model reaches from its pivot (m): over the floor, or in any direction when
        /// <paramref name="swept"/> (a model that falls over). 0 without a model; the engine's asset measures its own.
        /// </summary>
        protected virtual float ModelRadius(bool swept) => 0;

        /// <summary>How far the food's model reaches from its pivot (m); null without one.</summary>
        protected virtual float? FoodModelRadius => null;

        /// <summary>The floor one piece of food takes (m).</summary>
        public float FoodRadius => (FoodModelRadius ?? height * .125f) * foodScale;

        /// <summary>
        /// How far from the object its food comes to rest (m). Shared by placement and presentation: the food must
        /// clear the container and other objects at any yaw.
        /// </summary>
        public float FoodLandingDistance => Mathf.Max(ModelRadius(false), height * .25f) + FoodRadius + .015f;

        /// <summary>
        /// The circle around the pivot the object keeps to itself (m), valid for every random yaw: its model, and
        /// the room its touch animation takes.
        /// </summary>
        public float FootprintRadius
        {
            get
            {
                float footprint = Mathf.Max(height * .75f, ModelRadius(animation == InteractiveAnimation.Topple));
                if (animation == InteractiveAnimation.Topple)
                    footprint = Mathf.Max(footprint, height);
                if (animation == InteractiveAnimation.Ring)
                    footprint = Mathf.Max(footprint, ModelRadius(false) + height * .33f);
                if (animation == InteractiveAnimation.Wobble)
                    footprint = Mathf.Max(footprint, ModelRadius(false) + height * .15f);
                if (animation == InteractiveAnimation.DropFruit || animation == InteractiveAnimation.SpillFood)
                    footprint = Mathf.Max(footprint, FoodLandingDistance + FoodRadius);
                return footprint;
            }
        }
    }
}
