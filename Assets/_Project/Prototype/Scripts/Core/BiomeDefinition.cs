using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// One virtual biome (plan stage 3): what it sounds like, how its tile looks, and (stage 5) how fast the mole moves
    /// in it. Real content (snow, meadow, swamp, leaves) is added as assets later; the system never names a biome.
    /// Tile brightness is derived from the texture (or the placeholder colour) so the contrast rule and the art use
    /// the same number.
    /// </summary>
    [CreateAssetMenu(menuName = "Mole Hunt/Biome Definition")]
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
        [Min(.05f)] public float textureWorldSize = .35f;
        [Range(0, 1)] public float smoothness = .12f;
        public Color tileColor = Color.magenta;
        [Tooltip("가장자리 테두리 칸의 색")]
        public Color edgeColor = new Color(.12f, .1f, .08f);
        [Tooltip("가장자리에 랜덤 배치할 장식 프리팹 (비어도 됨, 3단계 뒤)")]
        public GameObject[] decorations;
        [Tooltip("가장자리 칸 몇 개마다 장식 하나를 놓는지 (6 = 여섯 칸마다 하나)")]
        [Min(1)] public int decorationSpacing = 6;
        [Header("생성")]
        [Min(0)] public float weight = 1;
        [Header("5단계")]
        [Tooltip("이 바이옴 위에서 두더지 속도 배율 (1 = 변화 없음)")]
        [Min(.1f)] public float speedMultiplier = 1;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        float? cachedBrightness; Texture2D cachedFor;

        /// <summary>Relative luminance (0~1) of the tile as the camera would see it: texture average, else the colour.</summary>
        public float TileBrightness
        {
            get
            {
                if (cachedBrightness.HasValue && cachedFor == tileTexture) return cachedBrightness.Value;
                float value = Luminance(tileColor);
                if (tileTexture && tileTexture.isReadable)
                {
                    try
                    {
                        var pixels = tileTexture.GetPixels32(); double sum = 0;
                        foreach (var p in pixels) sum += Luminance(new Color(p.r / 255f, p.g / 255f, p.b / 255f));
                        if (pixels.Length > 0) value = (float)(sum / pixels.Length);
                    }
                    catch (UnityException) { }
                }
                cachedBrightness = value; cachedFor = tileTexture; return value;
            }
        }
        /// <summary>Same formula for tiles and camera colours (plan 3-8): relative luminance.</summary>
        public static float Luminance(Color c) => .2126f * c.r + .7152f * c.g + .0722f * c.b;
    }
}
