using System;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The list of boss stages: who waits at each (a silhouette until the stage opens), where it stands, and the
    /// way in. Entering is the app's (the camera permission, the fade, the charge): this only says which stage.
    /// </summary>
    internal sealed class BossStagesPage : ISheetPage
    {
        readonly SignalHunterApp game;
        readonly MenuState menu;
        readonly MonsterPortraits portraits;
        readonly Action<int> enter;

        public BossStagesPage(SignalHunterApp game, MenuState menu, MonsterPortraits portraits, Action<int> enter)
        {
            this.game = game;
            this.menu = menu;
            this.portraits = portraits;
            this.enter = enter;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        public string Title => Words.home.boss;
        public string[] Tabs => Array.Empty<string>();

        public void Draw(float ix, float iy, float iw, float ih)
        {
            // Only BP is spent here. Each stage shows who waits there, like the codex: a silhouette until it opens.
            ChargeWidgets.Draw(
                Progress,
                new Rect(ix, iy, iw, ChargeWidgets.Line),
                Words.common.bp,
                SignalIconId.ChargeBp,
                Progress.BossCharges(SignalHunterApp.Now)
            );
            const float row = 120,
                tall = 108,
                portrait = 84;
            float listTop = iy + ChargeWidgets.Line + 12,
                content = Catalog.bosses.Length * row - (row - tall),
                room = ih - ChargeWidgets.Line - 12 - (string.IsNullOrEmpty(menu.Notice) ? 0 : 68);
            bool scrolls = content > room + .5f;
            float listHeight = scrolls ? Mathf.Max(80, room) : content,
                cardWidth = scrolls ? iw - 25 : iw;
            menu.Scroll = GUI.BeginScrollView(
                new Rect(ix, listTop, iw, listHeight),
                menu.Scroll,
                new Rect(0, 0, cardWidth, content)
            );
            for (int i = 0; i < Catalog.bosses.Length; i++)
            {
                var stage = Catalog.bosses[i];
                int cleared = Progress.Player.Data.bossStagesCleared;
                bool open = game.Hunter.StageOpen(stage.stage);
                var card = new Rect(0, i * row, cardWidth, tall);
                // The whole card is the way in; a closed stage is not tappable.
                bool chosen = SignalSkin.Card(card, false, open);
                var face = new Rect(card.x + 12, card.y + 9, portrait, portrait);
                SignalSkin.Slot(face);
                if (stage.boss && Event.current.type == EventType.Repaint)
                {
                    var tint = GUI.color;
                    GUI.color = open ? Color.white : Color.black;
                    GUI.DrawTexture(
                        new Rect(face.x + 3, face.y + 3, portrait - 6, portrait - 6),
                        portraits.Of(stage.boss),
                        ScaleMode.ScaleToFit,
                        true
                    );
                    GUI.color = tint;
                }
                float tx = face.xMax + 14,
                    button = 104,
                    tw = card.xMax - 14 - button - 10 - tx;
                SignalSkin.Text(
                    new Rect(tx, card.y + 10, tw, 24),
                    string.Format(Words.common.stage, stage.stage),
                    15,
                    true,
                    TextAnchor.MiddleLeft
                );
                SignalSkin.Text(
                    new Rect(tx, card.y + 32, tw, 30),
                    open ? stage.displayName : Words.common.unknown,
                    21,
                    false,
                    TextAnchor.MiddleLeft,
                    true
                );
                // Under the name: only where the stage stands (cleared, or what opens it). What it pays is not listed.
                string state =
                    stage.stage <= cleared ? Words.common.cleared
                    : open ? ""
                    : string.Format(Words.home.unlockAfter, stage.stage - 1);
                SignalSkin.Text(new Rect(tx, card.y + 62, tw, 34), state, 15, true, TextAnchor.UpperLeft);
                // At the card's right edge, written on it rather than boxed: what a tap does, and what it takes (one BP orb).
                float bx = card.xMax - 14 - button;
                if (open)
                {
                    CozyGui.Title(
                        new Rect(bx, card.y + 22, button - 24, 32),
                        Words.home.challenge,
                        22,
                        SignalSkin.Ink,
                        TextAnchor.MiddleRight,
                        true
                    );
                    CozyIcons.Draw(new Rect(card.xMax - 14 - 18, card.y + 29, 18, 18), CozyIcon.Play, SignalSkin.Ink);
                    if (Catalog.chargesEnabled)
                        ChargeWidgets.Cost(new Rect(bx + 24, card.y + 58, button - 24, 22), SignalIconId.ChargeBp, SignalSkin.InkSoft);
                }
                else
                    SignalSkin.DrawIcon(new Rect(bx + button - 44, card.y + 34, 32, 32), SignalSkin.Icon(SignalIconId.Lock), true);
                if (chosen)
                {
                    enter(stage.stage);
                    break;
                }
            }
            GUI.EndScrollView();
            SignalSkin.Text(new Rect(ix, listTop + listHeight + 8, iw, 60), menu.Notice, 17, true);
        }
    }
}
