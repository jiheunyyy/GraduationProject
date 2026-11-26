using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

public static class AuditUnusedAssets
{
    public static object Run()
    {
        var paths = AssetDatabase
            .GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p))
            .ToArray();
        var incoming = new Dictionary<string, List<string>>();
        foreach (var path in paths)
        foreach (var dependency in AssetDatabase.GetDependencies(path, false).Where(p => p != path))
        {
            if (!incoming.ContainsKey(dependency))
                incoming[dependency] = new List<string>();
            incoming[dependency].Add(path);
        }
        var candidates = paths
            .Where(p =>
                p.StartsWith("Assets/_Project/")
                && !incoming.ContainsKey(p)
                && !p.Contains("/Resources/")
                && !p.Contains("/Editor/")
                && !new[] { ".cs", ".md", ".txt", ".asmdef", ".unity" }.Contains(Path.GetExtension(p))
            )
            .ToArray();
        Directory.CreateDirectory("Temp/UnusedAudit");
        File.WriteAllLines("Temp/UnusedAudit/no-incoming-assets.txt", candidates);
        return new
        {
            candidates,
            note = "Candidates only: string-based loads and development tools must be checked before deletion.",
        };
    }
}
