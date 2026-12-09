using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>A product front end that draws the battle screen itself; without one the shared BattleHud is used.</summary>
    public interface IBattleFrontEnd
    {
        void DrawBattle(BossBattleController battle);
    }
}
