using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Editor;

public static class VerifyFeedbackFixes
{
    public static object Run()
    {
        var results = new List<string>();
        foreach (var type in new[] { typeof(BehaviourVerification), typeof(StimulusVerification),
            typeof(SensorVerification), typeof(FloorColorVerification), typeof(FloorScanVerification),
            typeof(RoundVerification), typeof(EventVerification) })
        {
            try { type.GetMethod("Run").Invoke(null, null); results.Add(type.Name + ": PASS"); }
            catch (Exception e) { results.Add(type.Name + ": FAIL " + (e.InnerException ?? e).Message); }
        }
        return results;
    }
}
