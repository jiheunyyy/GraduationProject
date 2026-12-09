using UnityEngine;

namespace SignalHunter
{
    [CreateAssetMenu(menuName = "Signal Hunter/Material")]
    public sealed class MaterialAsset : ScriptableObject
    {
        public string id,
            displayName;

        [TextArea]
        public string description;
        public Sprite icon;
    }
}
