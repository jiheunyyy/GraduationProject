using ArHunt.Core;

namespace ArHunt
{
    /// <summary>Owns preparation progress independently of the screen that displays it.</summary>
    public sealed class PreparationFlow
    {
        readonly HuntSession app;
        PreparedField shownField;
        public event System.Action ResetOccurred;
        public bool ShownReady { get; private set; }
        public bool ScanConfirmed { get; private set; }
        public bool FieldShown { get; private set; }
        public bool VoiceReview { get; private set; }

        public PreparationFlow(HuntSession app)
        {
            this.app = app;
        }

        public int Step =>
            !ScanConfirmed ? 0
            : !app.Sensors.VoiceReady || VoiceReview ? 1
            : 2;
        public bool ScanDone =>
            app.arInput.BoardPlaced
            && app.Prepared != null
            && app.FloorScanner.Area >= app.settings.minimumArea
            && app.arInput.Tracking
            && app.FloorScanner.PlayAreaReady;

        public void ObserveShownField()
        {
            shownField = app.Prepared;
            ShownReady = ScanDone;
        }

        public bool ConfirmScan()
        {
            if (ScanConfirmed || app.FloorScanner.Frozen || !ShownReady)
                return false;
            return ScanConfirmed = app.ConfirmShownBoard(shownField);
        }

        public void InvalidateScan()
        {
            ScanConfirmed = false;
            ShownReady = false;
            shownField = null;
        }

        public void Reset()
        {
            InvalidateScan();
            VoiceReview = FieldShown = false;
            app.Sensors.CancelPractice();
            if (app.Sensors.Enrolling)
                app.Sensors.CancelEnrollment();
            ResetOccurred?.Invoke();
        }

        public void StepBack(int step)
        {
            if (step == 2)
            {
                app.Sensors.CancelPractice();
                VoiceReview = true;
                if (FieldShown)
                {
                    app.HideBoardForScan();
                    FieldShown = false;
                }
            }
            else if (step == 1)
            {
                app.FloorScanner.Unfreeze();
                Reset();
                app.HideBoardForScan();
            }
        }

        public void ConfirmVoice()
        {
            app.Sensors.ConfirmCandidate();
            VoiceReview = false;
        }

        public void Tick()
        {
            if (app.Platform.ScansFloor && !app.Opening && !app.BossActive && app.Simulation == null && Step == 2)
                ShowReadyField();
        }

        public void ShowReadyField()
        {
            if (FieldShown)
                return;
            app.ShowPrepared();
            FieldShown = true;
        }
    }
}
