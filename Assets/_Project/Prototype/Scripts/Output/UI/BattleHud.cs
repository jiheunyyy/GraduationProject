using UnityEngine;
using MoleHunt.Prototype.Core;

namespace MoleHunt.Prototype
{
    public sealed class BattleHud
    {
        public void Draw(BossBattleController controller)
        {
            if(!controller.Active) return;
            GUI.depth=-110; CozyGui.Begin(); float w=CozyGui.Width,h=CozyGui.Height;
            var top=new Rect(16,CozyGui.SafeTop,w-32,106); CozyGui.Card(top);
            CozyGui.Title(new Rect(32,top.y+10,w-112,28),$"{controller.MonsterName} · {controller.Battle.Turn}턴",22);
            if(CozyGui.IconButton(new Rect(w-64,top.y+6,36,36),CozyIcon.Back,CozyGui.Sky,CozyGui.SkyDark,hitPadding:6)) { controller.Exit(!controller.Captured); CozyGui.End(); return; }
            Bar(new Rect(32,top.y+46,w-64,22),controller.Captured ? "몬스터" : "보스",controller.Battle.BossHealth,controller.Battle.MaximumBossHealth,CozyGui.AlertRed);
            Bar(new Rect(32,top.y+76,w-64,22),"나",controller.Battle.PlayerHealth,controller.Battle.MaximumPlayerHealth,CozyGui.Leaf);
            CozyGui.Crosshair(new Vector2(w*.5f,h*.5f));
            if(controller.Battle.Finished)
            {
                AimText(w,h*.5f-80,controller.Battle.Phase==BattlePhase.Won ? "토벌 성공" : "전투 패배",24);
                if(!string.IsNullOrEmpty(controller.RewardText))AimText(w,h*.5f-44,controller.RewardText,18);
                if(CozyGui.Primary(new Rect(w*.5f-120,h-CozyGui.SafeBottom-80,240,56),controller.Captured ? "몰이 결과" : "다시 도전")) { if(controller.Captured) controller.Exit(false); else controller.Retry(); }
            }
            else if(!controller.Available) AimText(w,h*.5f-60,"추적 대기",18);
            else if(controller.Battle.Phase==BattlePhase.PlayerTurn)
            {
                if(controller.Battle.Combo.Count>0) AimText(w,top.yMax+16,controller.ComboText,18);
                if(controller.Battle.CanAttack) AimText(w,top.yMax+44,controller.Battle.Spell.Name,20);
                const float action=96, reset=48;
                float bottom=h-CozyGui.SafeBottom;
                var attackRect=new Rect(w*.5f-action*.5f,bottom-action-110,action,action);
                if(CozyGui.CircleButton(attackRect,CozyIcon.Target,CozyGui.Leaf,CozyGui.LeafDark,controller.Battle.CanAttack)) controller.Attack();
                if(CozyGui.CircleButton(new Rect(w*.5f-reset*.5f,bottom-reset-16,reset,reset),CozyIcon.Refresh,CozyGui.Sky,CozyGui.SkyDark,controller.Battle.Combo.Count>0)) controller.ResetCombo();
            }
            else if(controller.Battle.Phase==BattlePhase.BossTell)
            {
                AimText(w,h*.5f-82,$"{controller.Battle.AttackName} {controller.Battle.Remaining:F1}",20);
                AimText(w,h*.5f-54,AttackSpellCatalog.DirectionName(controller.PlayerDirection),18);
            }
            else
            {
                string result=controller.Battle.Phase==BattlePhase.PlayerAttack
                    ? AttackResultText(controller.Battle)
                    : controller.Battle.Interrupted ? "공격 차단" : controller.Battle.Message;
                AimText(w,h*.5f-60,result,18);
            }
            CozyGui.End();
        }
        public static string AttackResultText(BossBattle battle) => battle.LastHitPart==BossPart.Miss ? "MISS" : $"{battle.LastDamage} 피해";
        static void AimText(float width,float y,string text,int size)
        {
            var rect=new Rect(16,y,width-32,26);
            var shadow=rect; shadow.position+=new Vector2(1,1);
            CozyGui.Text(shadow,text,size,new Color(0,0,0,.85f),TextAnchor.MiddleCenter);
            CozyGui.Text(rect,text,size,Color.white,TextAnchor.MiddleCenter);
        }
        static void Bar(Rect rect,string label,int value,int max,Color color)
        {
            CozyGui.Box(rect,CozyGui.Sky); var fill=rect; fill.width*=Mathf.Clamp01(value/(float)Mathf.Max(1,max)); CozyGui.Box(fill,color);
            CozyGui.Text(rect,$"{label}  {value} / {max}",18,CozyGui.Ink,TextAnchor.MiddleCenter);
        }
    }
}
