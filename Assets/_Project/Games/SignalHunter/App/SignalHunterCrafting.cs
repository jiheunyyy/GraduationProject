using System;
using System.Linq;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        RecipeDefinition FindRecipe(string id)=>catalog.recipes.FirstOrDefault(r=>r&&r.id==id);
        bool AtWorkbench=>!VerificationMode&&session.Opening&&!session.Boss.Active
            &&!session.FlowHud.SettingsOpen&&!session.FlowHud.RecordsOpen&&CurrentPage==Page.Crafting;

        public CraftStatus CraftAvailability(string recipeId)
        {
            if(!AtWorkbench)return CraftStatus.WorkbenchUnavailable;
            var recipe=FindRecipe(recipeId);
            return recipe?Progress.CraftAvailability(recipe.CraftRules()):CraftStatus.UnknownRecipe;
        }

        public CraftStatus Craft(string recipeId,string operationId)
        {
            if(!AtWorkbench)return CraftStatus.WorkbenchUnavailable;
            var recipe=FindRecipe(recipeId);
            var result=recipe?Progress.TryCraft(recipe.CraftRules(),operationId):CraftStatus.UnknownRecipe;
            notice=result==CraftStatus.Completed
                ? recipe.resultSpell?$"{recipe.resultSpell.displayName} 습득!":$"{recipe.resultItem.displayName} ×{recipe.resultAmount} 제작 완료"
                : CraftStatusText(result);
            return result;
        }

        static string CraftStatusText(CraftStatus status)
        {
            switch(status)
            {
                case CraftStatus.Ready:return "제작";
                case CraftStatus.Completed:return "제작 완료";
                case CraftStatus.Duplicate:return "이미 처리한 제작 요청";
                case CraftStatus.RecipeNotOwned:return "레시피 미획득";
                case CraftStatus.AlreadyLearned:return "이미 습득한 마법";
                case CraftStatus.InsufficientMaterials:return "재료 부족";
                case CraftStatus.InsufficientGold:return "골드 부족";
                case CraftStatus.InventoryFull:return "보유 수량 한도";
                case CraftStatus.StorageUnavailable:return "저장 복구 대기 중";
                case CraftStatus.SaveFailed:return "저장 실패 · 차감되지 않았어요. 다시 시도하세요";
                case CraftStatus.WorkbenchUnavailable:return "제작대에서 제작할 수 있어요";
                default:return "제작법을 선택하세요";
            }
        }

        void DrawCrafting(float x,float y,float width,float height)
        {
            var data=Progress.Player.Data;
            var available=catalog.recipes.Where(r=>data.knownRecipeIds.Contains(r.id)
                &&(tab==2?r.resultSpell!=null:r.resultItem&&r.resultItem.kind==(tab==0?ItemKind.Consumable:ItemKind.Equipment))).ToArray();
            if(selectedRecipe&&!available.Contains(selectedRecipe))selectedRecipe=null;
            string detail=selectedRecipe?selectedRecipe.displayName+"\n"
                +string.Join(" · ",selectedRecipe.ingredients.Select(i=>$"{i.material.displayName} {data.inventory.materials.Find(m=>m.id==i.material.id)?.quantity??0}/{i.amount}"))
                +"\n"+CraftGoldText(selectedRecipe)
                +"\n"+(selectedRecipe.resultSpell?$"{selectedRecipe.resultSpell.displayName} 영구 습득":$"{selectedRecipe.resultItem.displayName} ×{selectedRecipe.resultAmount}")
                :"목록에서 제작법을 선택하세요";
            CozyGui.Text(new Rect(x,y,width,125),detail,CozyGui.HintSize,CozyGui.Ink);
            var status=selectedRecipe?CraftAvailability(selectedRecipe.id):CraftStatus.UnknownRecipe;
            if(CozyGui.Primary(new Rect(x,y+130,width,50),CraftStatusText(status),status==CraftStatus.Ready))
                Craft(selectedRecipe.id,Guid.NewGuid().ToString("N"));
            CozyGui.Text(new Rect(x,y+185,width,60),notice,CozyGui.HintSize,CozyGui.InkSoft);
            listScroll=GUI.BeginScrollView(new Rect(x,y+255,width,Mathf.Max(80,height-255)),listScroll,new Rect(0,0,width-25,Mathf.Max(60,available.Length*65)));
            for(int i=0;i<available.Length;i++)
                if(CozyGui.Secondary(new Rect(0,i*65,width-30,55),available[i].displayName)){selectedRecipe=available[i];notice="";}
            if(available.Length==0)CozyGui.Text(new Rect(0,0,width-30,55),"획득한 레시피가 없어요",CozyGui.HintSize,CozyGui.InkSoft);
            GUI.EndScrollView();
        }
    }
}
