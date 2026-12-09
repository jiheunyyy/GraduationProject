using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Combat/Hunt Profile")]
    public sealed class MonsterHuntProfile : ScriptableObject
    {
        public HuntCreatureSettings settings = new HuntCreatureSettings();
    }
}
