using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class FieldLifecycle
    {
        readonly GameSettings settings;
        readonly HuntInputQueue inputs;
        public FieldPreparer Preparer { get; }
        public FloorGrid Grid { get; private set; }
        public HuntRound Round { get; private set; }
        public string Message { get; private set; }

        public FieldLifecycle(GameSettings settings, HuntInputQueue inputs)
        {
            this.settings = settings;
            this.inputs = inputs;
            Preparer = new FieldPreparer(settings);
        }

        public void Observe(FloorGrid grid) => Grid = grid;

        public bool Restart(bool scansFloor, bool boardPlaced, bool frozen, int layoutSeed, int roundSeed)
        {
            var confirmedHoles = scansFloor && frozen ? Round?.PreparedHoles : null;
            inputs.Clear("새 판 준비");
            Round = null;
            if (scansFloor && (!boardPlaced || Grid == null))
            {
                Preparer.Reset();
                Message = "바닥을 더 넓게 스캔해 주세요";
                return false;
            }
            int count = settings.HoleCountForArea(Grid.PlayableArea);
            if (
                confirmedHoles == null
                && !scansFloor
                && (Preparer.Prepared == null || !ReferenceEquals(Preparer.Prepared.Grid, Grid))
            )
                Preparer.RunNow(Grid, layoutSeed);
            var holes = Preparer.Prepared?.Placement.Holes;
            string placement = Preparer.Prepared?.Placement.Diagnostic ?? Preparer.LastFailure ?? "배치 없음";
            if (confirmedHoles != null)
            {
                holes = new Vector2[confirmedHoles.Count];
                for (int i = 0; i < holes.Length; i++)
                    holes[i] = confirmedHoles[i];
                placement = "확정한 굴 배치 유지";
            }
            if (holes != null)
                count = holes.Length;
            Message =
                count == 0 ? $"최소 {settings.minimumArea:F1}㎡가 필요해요. 바닥을 더 넓게 스캔해 주세요"
                : holes == null ? placement + " · 빈 부분을 이어서 비춰 주세요"
                : $"바닥 {Grid.PlayableArea:F2}㎡ · 굴 {count}개 · 시작할 수 있어요";
            // PC has no scan confirmation; its restart is the moment a field becomes playable.
            Replace(Grid, holes, count, null, roundSeed, selectMonster: !scansFloor);
            Debug.Log($"[BoardSetup] area={Grid.PlayableArea:F2}, {placement}");
            return true;
        }

        public bool Step(int layoutSeed, int roundSeed, double budgetMs, bool frozen, bool biomesEnabled)
        {
            var before = Preparer.Prepared;
            Preparer.Update(Grid, layoutSeed, budgetMs, allowGrow: !frozen);
            Message = Preparer.Status;
            var prepared = Preparer.Prepared;
            var roundGrid = prepared?.Grid ?? Grid;
            // Scan previews keep the current hunt target; the monster is chosen when the field is confirmed.
            if (IsStale(Round?.Grid, roundGrid, before, prepared))
                Replace(
                    roundGrid,
                    prepared?.Holes,
                    prepared?.HoleCount ?? 0,
                    biomesEnabled ? prepared?.Biomes : null,
                    roundSeed,
                    selectMonster: false
                );
            return !ReferenceEquals(before, prepared);
        }

        public void Confirm(PreparedField field, int seed, bool biomesEnabled)
        {
            Grid = field.Grid;
            Replace(Grid, field.Holes, field.HoleCount, biomesEnabled ? field.Biomes : null, seed, selectMonster: true);
        }

        void Replace(FloorGrid grid, Vector2[] holes, int count, BiomeLayout biomes, int seed, bool selectMonster)
        {
            BeforeReplace?.Invoke(grid, seed, selectMonster);
            inputs.Clear("필드 교체");
            Round = new HuntRound(
                grid,
                holes,
                settings.CreateHuntRules(count),
                settings.CreateRoundRules(),
                inputs,
                seed,
                Message
            );
            Round.SetBiomes(biomes);
        }

        public static bool IsStale(FloorGrid roundGrid, FloorGrid fieldGrid, PreparedField before, PreparedField now) =>
            roundGrid == null || !ReferenceEquals(roundGrid, fieldGrid) || !ReferenceEquals(before, now);

        /// <summary>(grid, seed, confirming): confirming is true only for a replace that makes the field playable.</summary>
        public System.Action<FloorGrid, int, bool> BeforeReplace;
    }
}
