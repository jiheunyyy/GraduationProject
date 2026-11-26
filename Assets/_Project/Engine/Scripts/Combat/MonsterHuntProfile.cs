using UnityEngine;

namespace MoleHunt.Prototype
{
    [CreateAssetMenu(menuName="Mole Hunt/Combat/Hunt Profile")]
    public sealed class MonsterHuntProfile : ScriptableObject
    {
        public HuntCreatureSettings settings=new HuntCreatureSettings();
    }
}
