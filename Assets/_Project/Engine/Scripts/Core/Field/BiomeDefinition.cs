using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// One virtual biome as the rules see it (plan stage 3): what it is called, how likely it is laid and (stage 5)
    /// how fast the monster moves in it. How it sounds and looks is no rule: the engine's asset type adds that, and
    /// the content (snow, meadow, swamp, leaves) is saved as that type. The system never names a biome.
    /// </summary>
    public class BiomeDefinition : ScriptableObject
    {
        [Tooltip("소리 슬롯·태그에 쓰는 짧은 id (예: snow). 비어 있으면 에셋 이름.")]
        public string id;
        public string displayName;

        [Header("생성")]
        [Min(0)]
        public float weight = 1;

        // A biome may slow the monster to a crawl or speed it up, but never stop it or make a patch unhearable.
        // The inspector and the settings' start-up check (GameSettings.ValidateFoundation) both hold to this range.
        public const float SlowestSpeed = .25f,
            FastestSpeed = 3;

        [Header("5단계")]
        [Tooltip("이 바이옴 위에서 두더지 속도 배율 (1 = 변화 없음)")]
        [Range(SlowestSpeed, FastestSpeed)]
        public float speedMultiplier = 1;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
    }
}
