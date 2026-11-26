using System;
using System.IO;
using System.Linq;
using SignalHunter.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class VerifyPlayerPresentation
{
    // Run immediately after each Android build, while its detailed packing report is current.
    public static object Run()
    {
        var report = BuildReport.GetLatestReport();
        if (!report || report.summary.result != BuildResult.Succeeded || report.summary.platform != BuildTarget.Android)
            throw new InvalidOperationException("Build an Android player successfully first.");
        var apk = Path.GetFileName(report.summary.outputPath);
        bool signal = apk == "SignalHunter.apk" || apk == "SignalHunter-test.apk";
        if (!signal && apk != "MoleHunt.apk")
            throw new InvalidOperationException("Unrecognized product: " + apk);
        const string folder = SignalHunterSetup.Root + "/Presentation/";
        var expected = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(".meta")).Select(path => path.Replace('\\', '/')).ToArray();
        var packed = report.packedAssets.SelectMany(group => group.contents)
            .Select(asset => asset.sourceAssetPath).ToHashSet();
        if (expected.Length == 0 || !packed.Any(path => path.EndsWith("GameSettings.asset")))
            throw new InvalidOperationException("Missing catalog or incomplete player packing report");
        var incorrect = expected.Where(path => packed.Contains(path) != signal).ToArray();
        if (incorrect.Length != 0)
            throw new Exception(apk + " unexpected presentation assets: " + string.Join(", ", incorrect));
        return new { apk, checkedAssets = expected.Length, included = expected.Count(packed.Contains),
            bytes = new FileInfo(report.summary.outputPath).Length };
    }
}
