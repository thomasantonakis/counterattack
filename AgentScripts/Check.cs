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
                a.SendMessage("Fit");
                manager.ShowStats();
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(a.panel);
                Canvas.ForceUpdateCanvases();
                var c=a.scroll.content;
                var grid=(RectTransform)c.Find("StatsGrid");
                report+=size+" scale "+a.panel.localScale.x+" viewport "+a.scroll.viewport.rect.size+" content "+c.rect.size+" grid "+grid.rect.size+" bottom "+(grid.anchoredPosition.y-(1-grid.pivot.y)*grid.rect.height)+"\n";
                foreach(Transform t in c) if(t.gameObject.activeSelf) report+=t.name+" "+((RectTransform)t).rect.size+" ";
                report+="\n";
            }
            a.homeScorers.text=string.Join("\n",Enumerable.Repeat("Long name 34'",15));
            a.SendMessage("Fit");
            report+="many scorers "+a.header.sizeDelta.y+" comparisons "+a.comparisons.Length;
        }
        finally { Object.DestroyImmediate(go); }
        return report+" dirty="+scene.isDirty;
    }
}
