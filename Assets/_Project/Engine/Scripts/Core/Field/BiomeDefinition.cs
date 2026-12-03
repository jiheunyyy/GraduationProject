using UnityEngine;

namespace ArHunt.Core
{
    [System.Serializable]
    public sealed class BiomeDecorationSettings
    {
        [Min(0)]
        public int maximumTotal = 40;

        [Min(0)]
        public float minimumSpacing = .3f,
            footprintGap = .12f;

        public void Validate()
        {
            if (
                maximumTotal < 0
                || !float.IsFinite(minimumSpacing)
                || minimumSpacing < 0
                || !float.IsFinite(footprintGap)
                || footprintGap < 0
            )
                throw new System.ArgumentException("Check the biome decoration's spacing and total count.");
        }
    }

    /// <summary>
    /// One virtual biome (plan stage 3): what it sounds like, how its tile looks, and (stage 5) how fast the mole moves
    /// in it. Real content (snow, meadow, swamp, leaves) is added as assets later; the system never names a biome.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/Biome Definition")]
    public sealed class BiomeDefinition : ScriptableObject
    {
        [Tooltip("소리 슬롯·태그에 쓰는 짧은 id (예: snow). 비어 있으면 에셋 이름.")]
        public string id;
        public string displayName;

        [Header("소리")]
        [Tooltip("두더지가 이 바이옴을 지날 때의 반복음. 비어 있으면 임시 톤.")]
        public AudioClip movementLoop;

        [Header("타일")]
        [Tooltip("textureWorldSize 미터 단위로 반복되는 윗면 텍스처. 비어 있으면 단색.")]
        public Texture2D tileTexture;

        [Min(.05f)]
        public float textureWorldSize = .35f;

        [Range(0, 1)]
        public float smoothness = .12f;
        public Color tileColor = Color.magenta;

        [Tooltip("가장자리에 랜덤 배치할 장식 프리팹 (비어도 됨, 3단계 뒤)")]
        public GameObject[] decorations;

        [Tooltip("가장자리 칸 몇 개마다 장식 하나를 놓는지 (6 = 여섯 칸마다 하나)")]
        [Min(1)]
        public int decorationSpacing = 6;

        [Min(0)]
        public float decorationsPerSquareMetre = 4;

        [Min(0)]
        public int maximumDecorations = 12;

        [Header("생성")]
        [Min(0)]
        public float weight = 1;

        [Header("5단계")]
        [Tooltip("이 바이옴 위에서 두더지 속도 배율 (1 = 변화 없음)")]
        [Min(.1f)]
        public float speedMultiplier = 1;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
    }
}
