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
            var type in new[]
            {
                typeof(BehaviourVerification),
                typeof(StimulusVerification),
                typeof(SensorVerification),
                typeof(FloorColorVerification),
                typeof(FloorScanVerification),
                typeof(RoundVerification),
                typeof(EventVerification),
            }
        )
        {
            try
            {
                type.GetMethod("Run").Invoke(null, null);
                results.Add(type.Name + ": PASS");
            }
            catch (Exception e)
            {
                failures.Add(new Exception(type.Name, e.InnerException ?? e));
            }
        }
        if (failures.Count > 0)
            throw new AggregateException("Core regression failed", failures);
        return new { passed = results.Count, checks = results };
    }
}
