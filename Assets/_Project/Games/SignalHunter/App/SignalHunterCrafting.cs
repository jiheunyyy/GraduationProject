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
            // Something made is a popup of its own (with its jingle); only what went wrong is said under the bench.
            if(result==CraftStatus.Completed){notice="";ShowCrafted(recipe);}
            else{notice=CraftStatusText(result);SignalAudio.Play("error");}
            return result;
        }

        static string CraftStatusText(CraftStatus status)
        {
            switch(status)
            {
                case CraftStatus.Ready:return "제작";
                case CraftStatus.Completed:return "제작 완료";
                case CraftStatus.Duplicate:return "이미 처리한 제작 요청";
                case CraftStatus.RecipeNotOwned:return "제작법을 아직 몰라요";
                case CraftStatus.AlreadyLearned:return "이미 습득한 마법";
                case CraftStatus.InsufficientMaterials:return "재료 부족";
                case CraftStatus.InsufficientGold:return "골드 부족";
                case CraftStatus.InventoryFull:return "보유 수량 한도";
                case CraftStatus.StorageUnavailable:return "저장 복구 대기 중";
                case CraftStatus.SaveFailed:return "저장하지 못해 차감되지 않았어요. 다시 시도하세요";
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
            // Top: the workbench. The selected recipe, what it needs against what is owned, and the craft button.
            // Room for the result, two ingredients and the gold line above the button; a longer recipe makes it taller.
            int lines=selectedRecipe?selectedRecipe.ingredients.Length+1:0;
            var bench=new Rect(x,y,width,210+Mathf.Max(0,lines-3)*26);SignalSkin.Panel(bench);
            if(selectedRecipe)
            {
                string result=selectedRecipe.resultSpell?$"{selectedRecipe.resultSpell.displayName} 영구 습득":$"{selectedRecipe.resultItem.displayName} ×{selectedRecipe.resultAmount}";
                SignalSkin.Text(new Rect(bench.x+24,bench.y+16,bench.width-48,34),result,21,false,TextAnchor.MiddleLeft,true);
                float line=bench.y+52;
                foreach(var ingredient in selectedRecipe.ingredients)
                {
                    int have=data.inventory.materials.Find(m=>m.id==ingredient.material.id)?.quantity??0;bool enough=have>=ingredient.amount;
                    // Its picture and what it is against the left edge, how many against the right.
                    SignalSkin.DrawIcon(new Rect(bench.x+22,line+1,24,24),ingredient.material.icon?ingredient.material.icon.texture:SignalSkin.Icon(ingredient.material.id),false,true);
                    SignalSkin.Text(new Rect(bench.x+54,line,bench.width-78,26),ingredient.material.displayName,17,!enough,TextAnchor.MiddleLeft);
                    SignalSkin.Text(new Rect(bench.x+24,line,bench.width-48,26),$"{have} / {ingredient.amount}"+(enough?"":" 부족"),17,!enough,TextAnchor.MiddleRight);
                    line+=26;
                }
                bool afford=selectedRecipe.CanAffordGold(data.gold);
                SignalSkin.DrawIcon(new Rect(bench.x+22,line+1,24,24),SignalSkin.Icon("gold"),false,true);
                SignalSkin.Text(new Rect(bench.x+54,line,bench.width-78,26),"골드",17,!afford,TextAnchor.MiddleLeft);
                SignalSkin.Text(new Rect(bench.x+24,line,bench.width-48,26),$"{data.gold:N0} / {selectedRecipe.goldCost:N0}"+(afford?"":" 부족"),17,!afford,TextAnchor.MiddleRight);
            }
            else SignalSkin.Text(new Rect(bench.x+24,bench.y+16,bench.width-48,bench.height-104),available.Length>0?"아래에서 만들 것을 고르세요.\n필요한 재료와 골드가 여기에 표시돼요.":"이 종류의 제작법이 아직 없어요.",18,true,TextAnchor.MiddleCenter);
            var status=selectedRecipe?CraftAvailability(selectedRecipe.id):CraftStatus.UnknownRecipe;
            if(SignalSkin.IconButton(new Rect(bench.x+24,bench.yMax-SignalSkin.ControlHeight-22,bench.width-48,SignalSkin.ControlHeight),CraftStatusText(status),"action_craft",SignalSkin.Tone.Gold,status==CraftStatus.Ready,22))
                Craft(selectedRecipe.id,Guid.NewGuid().ToString("N"));
            // The line under the bench is only there while it has something to say.
            float listTop=bench.yMax+12;
            if(!string.IsNullOrEmpty(notice)){SignalSkin.Text(new Rect(x,bench.yMax+4,width,30),notice,16,true,TextAnchor.MiddleCenter);listTop=bench.yMax+38;}
            // Known recipes as a grid; what can be crafted right now is lit, the rest is dimmed.
            Grid(x,listTop,width,y+height-listTop,FillCells(available.Length,y+height-listTop,ItemCell),ItemCell,(i,r)=>
            {
                if(i>=available.Length){SignalSkin.Slot(r);return;}
                var recipe=available[i];string name=recipe.resultSpell?recipe.resultSpell.displayName:recipe.resultItem.displayName;
                bool ready=Progress.CraftAvailability(recipe.CraftRules())==CraftStatus.Ready;
                if(Tile(r,name,sprite:recipe.icon?recipe.icon:recipe.resultSpell?recipe.resultSpell.icon:recipe.resultItem.icon,iconId:recipe.resultSpell?"element_"+(string.IsNullOrEmpty(recipe.resultSpell.elementId)?"none":recipe.resultSpell.elementId):recipe.resultItem.id,glyph:Glyph(name),glyphColor:new Color(1f,.84f,.5f),badge:recipe.resultAmount>1?"×"+recipe.resultAmount:null,selected:selectedRecipe==recipe,dim:!ready)){selectedRecipe=recipe;notice="";}
            });
        }
    }
}
