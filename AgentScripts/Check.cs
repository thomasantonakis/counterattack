using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using System.Linq;
public static class Check
{
    public static string Run()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var go=new GameObject("Preview",typeof(RectTransform),typeof(Canvas));
        go.hideFlags=HideFlags.HideAndDontSave;
        var report="";
        try
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PostMatchReportEditorTools.PrefabPath);
            var root=Object.Instantiate(prefab,go.transform,false);
            var a=root.GetComponent<AuroraReport>();
            root.SetActive(true);
            var manager=root.GetComponent<PostMatchReportController>();
            var data=new SerializedObject(root.GetComponent<EndGamePanelManager>());
            foreach(var key in new[]{"homeStatsTexts","statTitleTexts","awayStatsTexts"})
            {
                var array=data.FindProperty(key);
                report+=key+" "+Enumerable.Range(0,array.arraySize).Count(i=>array.GetArrayElementAtIndex(i).objectReferenceValue!=null)+"\n";
            }
            a.score.text="3 - 2";
            a.homeScorers.text="Fraser 12', 76'\nRoss 41'";
            a.awayScorers.text="Vega 27'\nSilva 64'";
            a.header.Find("ScoreRow/HomeTeamText").GetComponent<TMP_Text>().text="Inverness Caledonian Thistle";
            foreach(var size in new[]{new Vector2(1280,720),new Vector2(1440,900),new Vector2(1920,1080)})
            {
                ((RectTransform)go.transform).sizeDelta=size;
                typeof(AuroraReport).GetMethod("Fit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(a, null);
                manager.ShowStats();
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(a.panel);
                Canvas.ForceUpdateCanvases();
                var c=a.scroll.content;
                var grid=(RectTransform)c.Find("StatsGrid");
                report+=size+" scale "+a.panel.localScale.x+" viewport "+a.scroll.viewport.rect.size+" content "+c.rect.size+" grid "+grid.rect.size+" bottom "+(grid.anchoredPosition.y-grid.pivot.y*grid.rect.height)+"\n";
                foreach(Transform t in c) if(t.gameObject.activeSelf) report+=t.name+" "+((RectTransform)t).rect.size+" ";
                report+="\n";
            }
            manager.ShowReport(null,true);
            foreach(var select in new System.Action[]{manager.ShowPlayers,manager.ShowPitch,manager.ShowLuck,manager.ShowRatings,manager.ShowStats})
            {
                select();
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(a.panel);
                var content=a.scroll.content;
                var bottom=content.Cast<RectTransform>().Where(t=>t.gameObject.activeSelf)
                    .Max(t=>-t.anchoredPosition.y+t.pivot.y*t.rect.height);
                report+=select.Method.Name+" bottom="+bottom+" scroll="+content.rect.height+"\n";
                if(bottom>content.rect.height+1) throw new System.Exception("Inaccessible content");
            }
            a.homeScorers.text=string.Join("\n",Enumerable.Repeat("Long name 34'",15));
            typeof(AuroraReport).GetMethod("Fit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(a, null);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(a.panel);
            report+="many scorers "+a.header.rect.height+" comparisons "+a.comparisons.Length;
        }
        finally { Object.DestroyImmediate(go); }
        return report+" dirty="+scene.isDirty;
    }
}
