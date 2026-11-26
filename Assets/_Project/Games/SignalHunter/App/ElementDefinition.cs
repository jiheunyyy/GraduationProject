using UnityEngine;

namespace SignalHunter
{
    [CreateAssetMenu(menuName = "Signal Hunter/Element")]
    public sealed class ElementDefinition : ScriptableObject
    {
        public string id,
            displayName;
        public Color color = Color.white;
    }
}
