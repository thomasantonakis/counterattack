using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class EosBuildConfigMigration : IPreprocessBuildWithReport
{
    private static readonly Regex NumericDefaultFlags =
        new Regex(@"(""integratedPlatformManagementFlags""\s*:\s*)0(?=\s*[,}])");

    public int callbackOrder => -1;

    public void OnPreprocessBuild(BuildReport report)
    {
        string directory = Path.Combine(Application.streamingAssetsPath, "EOS");
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(directory, "eos_*_config.json"))
        {
            string original = File.ReadAllText(path);
            // An empty flag array decodes to the same zero bitmask without invoking EOS's numeric range check.
            string updated = NumericDefaultFlags.Replace(original, "${1}[]");
            if (updated != original)
            {
                File.WriteAllText(path, updated);
            }
        }
    }
}
