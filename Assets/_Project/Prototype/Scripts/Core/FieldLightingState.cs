namespace MoleHunt.Prototype.Core
{
    public enum FieldLightingMode { Off, Default, Estimated }

    /// <summary>
    /// Rule part of the field lighting (plan stage 1): which of the three states applies, independent of Unity
    /// objects so the editor verification can exercise it. Off = no field light at all (the pre-stage-1 look).
    /// Default = the runtime directional light with its default pose. Estimated = ARCore's estimate is fresh and
    /// drives the light and the ambient probe; once it goes stale the state drops back to Default.
    /// </summary>
    public sealed class FieldLightingState
    {
        /// <summary>Layer the UI mole portrait renders on (MolePortrait.Layer); the field light never lights it.</summary>
        public const int PortraitLayer = 29;
        public bool Enabled;
        public double TimeoutSeconds = 2;
        double lastEstimate = double.NegativeInfinity;
        public int Estimates { get; private set; }

        public void Estimate(double now) { lastEstimate = now; Estimates++; }
        public void Reset() { lastEstimate = double.NegativeInfinity; Estimates = 0; }
        public bool HasEstimate(double now) => now - lastEstimate <= TimeoutSeconds;
        public double EstimateAge(double now) => now - lastEstimate;
        public FieldLightingMode Mode(double now) => !Enabled ? FieldLightingMode.Off
            : HasEstimate(now) ? FieldLightingMode.Estimated : FieldLightingMode.Default;

        public static int CullingMask(int portraitLayer = PortraitLayer) => ~(1 << portraitLayer);
        /// <summary>A hidden (underground) mole must not cast a shadow: its position is the secret of the game.</summary>
        public static bool CastsShadow(float surfaceAmount) => surfaceAmount > 0;
    }
}
