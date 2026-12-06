using System.Collections.Generic;
using System.IO;
using System.Linq;
using CounterAttack.SteamIntegration;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using UnityEngine;

internal sealed class SteamCommercialBuildValidation : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
#if COUNTERATTACK_STEAM
        bool steam = true;
#else
        var group = BuildPipeline.GetBuildTargetGroup(report.summary.platform);
        string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group));
        var profile = BuildProfile.GetActiveBuildProfile();
        bool steam = defines.Split(';').Contains(EntitlementDistribution.SteamDefine)
            || profile?.scriptingDefines?.Contains(EntitlementDistribution.SteamDefine) == true;
#endif
        if (!steam) return;

        if (report.summary.platform is not (BuildTarget.StandaloneWindows64 or BuildTarget.StandaloneOSX))
            throw new BuildFailedException("Counter Attack's Steam configuration supports Windows x64 and macOS.");
        var issues = new List<string>();
        var catalog = ContentEntitlementCatalog.Read(Resources.Load<TextAsset>("dlc-catalog")?.text, issues);
        if (issues.Count > 0) throw new BuildFailedException("The bundled entitlement catalog is invalid.");
        if (SteamProductMapping.Load(catalog, out string error) == null)
            throw new BuildFailedException(error);

        if (Directory.Exists(Application.streamingAssetsPath) &&
            Directory.EnumerateFiles(Application.streamingAssetsPath, "steam_appid.txt", SearchOption.AllDirectories).Any())
            throw new BuildFailedException("Remove the development steam_appid.txt from StreamingAssets before building for Steam.");
    }
}
