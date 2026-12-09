using System;
using System.Collections.Generic;
using ArHunt.Editor;

public static class VerifyCoreRegression
{
    public static object Run()
    {
        var results = new List<string>();
        var failures = new List<Exception>();
        foreach (
            var (name, run) in new (string, Func<object>)[]
            {
                (nameof(BehaviourVerification), BehaviourVerification.Run),
                (nameof(StimulusVerification), StimulusVerification.Run),
                (nameof(SensorVerification), SensorVerification.Run),
                (nameof(FloorColorVerification), FloorColorVerification.Run),
                (nameof(FloorScanVerification), FloorScanVerification.Run),
                (nameof(RoundVerification), RoundVerification.Run),
                (nameof(EventVerification), EventVerification.Run),
                (nameof(DepthVerification), DepthVerification.Run),
                (nameof(FieldRenderingVerification), FieldRenderingVerification.Run),
                (nameof(HapticVerification), HapticVerification.Run),
                (nameof(InstallationVerification), InstallationVerification.Run),
                (nameof(InteractionVerification), InteractionVerification.Run),
                (nameof(RecordVerification), RecordVerification.Run),
                (nameof(TorchVerification), TorchVerification.Run),
            }
        )
        {
            try
            {
                run();
                results.Add(name + ": PASS");
            }
            catch (Exception e)
            {
                failures.Add(new Exception(name, e));
            }
        }
        if (failures.Count > 0)
            throw new AggregateException("Core regression failed", failures);
        return new { passed = results.Count, checks = results };
    }
}
