using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// A biome as it is saved and shown: the rules' definition, and with it the sound of the monster moving through
    /// it, the tile it is drawn with and the decorations set along its edge.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/Biome Definition")]
    public sealed class BiomeAsset : BiomeDefinition
    {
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
    }
}
