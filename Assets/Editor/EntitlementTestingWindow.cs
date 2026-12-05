using UnityEditor;
using UnityEngine;

internal sealed class EntitlementTestingWindow : EditorWindow
{
    private Vector2 scroll;

    [MenuItem("Tools/Counter Attack/Entitlements")]
    private static void Open() => GetWindow<EntitlementTestingWindow>("Entitlements");

    private void OnInspectorUpdate() => Repaint();

    private void OnGUI()
    {
        var manager = EntitlementManager.Instance;
        var mock = manager.DevelopmentProvider;
        EditorGUILayout.LabelField("Provider", manager.ProviderName);
        EditorGUILayout.LabelField("Status", manager.Status.ToString());
        OfflineContentAccess.Enabled = EditorGUILayout.ToggleLeft("Enforce DLC in offline setup", OfflineContentAccess.Enabled);
        CounterAttack.Online.OnlineEntitlementDevelopment.Enforce = EditorGUILayout.ToggleLeft(
            "Enforce DLC in EOS setup (both seats)", CounterAttack.Online.OnlineEntitlementDevelopment.Enforce);
        EditorGUILayout.HelpBox("Each Editor reports its own mock ownership. Set the other manager's grants in their Editor.", MessageType.Info);
        if (!string.IsNullOrEmpty(manager.LastError))
            EditorGUILayout.HelpBox(manager.LastError, MessageType.Warning);

        using (new EditorGUI.DisabledScope(mock == null || manager.Status == EntitlementAvailability.Initializing))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Initialize"))
                {
                    mock?.ResetInitialization();
                    _ = manager.InitializeAsync();
                }
                if (GUILayout.Button("Refresh")) _ = manager.RefreshEntitlementsAsync();
            }

            if (mock == null) return;

            mock.FailInitialization = EditorGUILayout.ToggleLeft("Simulate initialization failure", mock.FailInitialization);
            mock.SimulateUnavailable = EditorGUILayout.ToggleLeft("Simulate unavailable ownership", mock.SimulateUnavailable);
            mock.InitializationDelayMilliseconds = EditorGUILayout.IntSlider("Initialization delay (ms)",
                mock.InitializationDelayMilliseconds, 0, 5000);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Base game only")) mock.SetAllOwned(false);
                if (GUILayout.Button("All DLCs owned")) mock.SetAllOwned(true);
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var entitlement in manager.Catalog.Values)
            {
                bool baseGame = entitlement.Id == EntitlementManager.BaseGame;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (baseGame)
                        EditorGUILayout.LabelField(entitlement.DisplayName);
                    else
                    {
                        bool selected = mock.IsSelected(entitlement.Id);
                        bool next = EditorGUILayout.ToggleLeft(new GUIContent(entitlement.DisplayName, entitlement.Id), selected);
                        if (next != selected) mock.SetOwned(entitlement.Id, next);
                    }
                    EditorGUILayout.LabelField(manager.GetOwnership(entitlement.Id).ToString(), GUILayout.Width(85));
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
