using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>A scan selects one target. Retries and previews keep the same model, portrait and rules.</summary>
    internal sealed class HuntTargetSelection
    {
        readonly GameSettings settings;
        readonly BoardView board;
        readonly MonsterPortrait portrait;
        bool needsSelection = true;
        bool reportedError;

        public MonsterDefinition Current { get; private set; }

        public HuntTargetSelection(GameSettings settings, BoardView board, MonsterPortrait portrait)
        {
            this.settings = settings;
            this.board = board;
            this.portrait = portrait;
            PresentTarget();
        }

        public void BeginScan() => needsSelection = true;

        public void SelectForField(
            FloorGrid grid,
            int seed,
            bool confirmed,
            Func<FloorGrid, int, MonsterDefinition> choose
        )
        {
            if (!confirmed || !needsSelection || choose == null)
                return;
            try
            {
                var selected = choose(grid, seed);
                if (!selected)
                    return;
                settings.ReplaceHuntTarget(selected);
            }
            catch (Exception error)
            {
                if (!reportedError)
                {
                    reportedError = true;
                    Debug.LogWarning("몬스터 선택 실패. 현재 대상을 유지합니다: " + error.Message);
                }
                return;
            }
            needsSelection = false;
            PresentTarget();
        }

        public void Restore(MonsterDefinition original)
        {
            if (!original)
                throw new ArgumentNullException(nameof(original));
            settings.ReplaceHuntTarget(original);
            PresentTarget();
            BeginScan();
        }

        void PresentTarget()
        {
            Current = settings.HuntTarget;
            board.ConfigureTarget(Current);
            if (portrait)
                portrait.Initialize(Current.Portrait, Current.portrait);
        }
    }
}
