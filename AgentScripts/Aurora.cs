using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using TMPro;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

public static class Aurora
{
    static TMP_FontAsset body, display;
    static Color ink = new Color(.065f,.06f,.145f,.86f);
    static Color mint => AuroraReport.Mint;
    static RectTransform Rect(Transform p,string name) => (RectTransform)p.Find(name);
    static void Place(Transform t,float x,float y,float w,float h)
    {
        var r=(RectTransform)t;
        r.anchorMin=new Vector2(x,y); r.anchorMax=new Vector2(x+w,y+h);
        r.pivot=Vector2.one*.5f;
        r.offsetMin=r.offsetMax=Vector2.zero;
        r.localScale=Vector3.one;
    }
    static Image Box(Transform p,string n,Color c,float x=0,float y=0,float w=1,float h=1)
    {
        var i=new GameObject(n,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(p,false); Place(i.transform,x,y,w,h);
        i.color=c; i.raycastTarget=false; return i;
    }
    static void Style(TMP_Text t,float size,bool bold=false)
    {
        t.font=bold?display:body; t.fontStyle=bold?FontStyles.UpperCase:FontStyles.Normal;
        t.fontSize=t.fontSizeMax=size; t.fontSizeMin=size*.55f;
        t.enableAutoSizing=true; t.color=Color.white; t.alignment=TextAlignmentOptions.Center;
        t.margin=Vector4.zero; t.raycastTarget=false; t.textWrappingMode=TextWrappingModes.NoWrap;
        t.overflowMode=TextOverflowModes.Overflow;
    }
    static TMP_Text Caption(Transform p,string n,float x,float y,float w,float h)
    {
        var t=new GameObject(n,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        t.transform.SetParent(p,false); Place(t.transform,x,y,w,h);
        Style(t,16); t.text=n; t.characterSpacing=12; t.color=mint; return t;
    }
    static void DisableLayout(Transform t)
    {
        foreach(var l in t.GetComponents<LayoutGroup>()) l.enabled=false;
        foreach(var f in t.GetComponents<ContentSizeFitter>()) f.enabled=false;
    }
    static void Apply(GameObject root)
    {
        if(root.GetComponent<AuroraReport>()) return;
        var a=root.AddComponent<AuroraReport>();
        var home=new System.Collections.Generic.List<Graphic>();
        var away=new System.Collections.Generic.List<Graphic>();
        var rows=new System.Collections.Generic.List<AuroraReport.Row>();
        Place(root.transform,0,0,1,1);
        root.GetComponent<Image>().color=new Color(.045f,.035f,.115f,.74f);
        var p=a.panel=Rect(root.transform,"RecapPanel");
        Place(p,.5f,.5f,0,0); p.sizeDelta=new Vector2(1920,1080); p.localScale=Vector3.one*2;
        p.GetComponent<Image>().color=Color.clear;
        if(p.Find("WhiteSurface")) p.Find("WhiteSurface").gameObject.SetActive(false);
        var s=Rect(p,"RecapScroll"); Place(s,0,.074f,1,.926f);
        a.scroll=s.GetComponent<ScrollRect>();
        var v=Rect(s,"Viewport"); Place(v,0,0,1,1);
        (v.GetComponent<Image>()??v.gameObject.AddComponent<Image>()).color=Color.clear;
        var c=Rect(v,"Content");
        c.anchorMin=Vector2.up; c.anchorMax=Vector2.one; c.pivot=new Vector2(.5f,1);
        c.sizeDelta=c.anchoredPosition=Vector2.zero;
        var layout=c.GetComponent<VerticalLayoutGroup>();
        layout.padding=new RectOffset(); layout.spacing=18; layout.childControlWidth=true;
        layout.childForceExpandWidth=true; layout.childControlHeight=false;
        layout.childForceExpandHeight=false; layout.childAlignment=TextAnchor.UpperCenter;
        var header=a.header=Rect(c,"ScoreRecap"); DisableLayout(header);
        header.sizeDelta=new Vector2(0,224);
        var bg=Box(header,"Header",ink); bg.transform.SetAsFirstSibling();
        var l=Box(bg.transform,"Home tint",Color.cyan,0,0,.48f,1);
        var r=Box(bg.transform,"Away tint",new Color(1,.5f,.3f),.52f,0,.48f,1);
        l.gameObject.AddComponent<AuroraTint>(); r.gameObject.AddComponent<AuroraTint>().away=true;
        home.Add(l); away.Add(r);
        var names=Rect(header,"ScoreRow"); DisableLayout(names);
        Place(names,0,1,1,0); names.sizeDelta=new Vector2(0,150); names.anchoredPosition=Vector2.down*75;
        var scorers=Rect(header,"ScorersRow"); DisableLayout(scorers);
        Place(scorers,0,0,1,1); scorers.offsetMax=new Vector2(0,-150); scorers.offsetMin=new Vector2(0,10);
        foreach(var side in new[]{"Home","Away"})
        {
            float x=side=="Home"?.02f:.64f;
            (side=="Home"?home:away).Add(Caption(names,side.ToUpperInvariant(),x,.74f,.34f,.2f));
            var team=Rect(names,side+"TeamText"); Place(team,x,0,.34f,.72f);
            Style(team.GetComponent<TMP_Text>(),50,true);
            var goals=Rect(scorers,side+"ScorersText"); Place(goals,x,0,.34f,1);
            var text=goals.GetComponent<TMP_Text>(); Style(text,19); text.enableAutoSizing=false;
            text.textWrappingMode=TextWrappingModes.Normal; text.alignment=TextAlignmentOptions.Top;
            if(side=="Home") a.homeScorers=text; else a.awayScorers=text;
        }
        var title=Rect(p,"Title"); title.SetParent(names,false); Place(title,.37f,.74f,.26f,.2f);
        var phase=title.GetComponent<TMP_Text>(); Style(phase,17); phase.color=mint;
        phase.fontStyle=FontStyles.UpperCase; phase.characterSpacing=12;
        a.score=Rect(names,"CenterScoreText").GetComponent<TMP_Text>();
        Place(a.score.transform,.36f,0,.28f,.74f); Style(a.score,94,true); a.score.fontSizeMin=18;
        a.message=Rect(header,"ScoreRecapText").GetComponent<TMP_Text>();
        Place(a.message.transform,.36f,0,.28f,1); a.message.rectTransform.offsetMax=new Vector2(0,-150);
        Style(a.message,18); a.message.textWrappingMode=TextWrappingModes.Normal;
        var grid=Rect(c,"StatsGrid"); DisableLayout(grid); grid.sizeDelta=new Vector2(0,612);
        foreach(Transform col in grid) { DisableLayout(col); Place(col,0,0,1,1); }
        for(int k=0;k<2;k++)
        {
            var card=Box(grid,k==0?"Left":"Right",ink,k==0?.04f:.515f,0,.445f,1);
            card.transform.SetAsFirstSibling();
        }
        for(int i=0;i<21;i++)
        {
            float x=i<11?.05f:.525f, y=1-(i%11+1)/11f, w=.425f, h=1/11f;
            bool heading=new[]{0,4,8,11,14,17}.Contains(i);
            TMP_Text Cell(string path,float start,float width)
            {
                var t=Rect(grid,path+(i+1).ToString("00")).GetComponent<TMP_Text>();
                Place(t.transform,x+start*w,y,width*w,h); Style(t,18);
                return t;
            }
            var label=Cell("StatTitles/StatTitle_",.30f,.40f);
            var left=Cell("HomeStats/HomeStat_",0,.19f); var right=Cell("AwayStats/AwayStat_",.81f,.19f);
            home.Add(left); away.Add(right);
            if(heading) { label.color=mint; label.characterSpacing=10; label.fontStyle=FontStyles.UpperCase; continue; }
            var line=Box(grid,"Comparison "+i,new Color(1,1,1,0),x,y,w,h);
            line.raycastTarget=true;
            var hover=line.gameObject.AddComponent<UnityEngine.UI.Selectable>(); hover.targetGraphic=line;
            line.color=Color.white;
            var colors=ColorBlock.defaultColorBlock; colors.normalColor=Color.clear;
            colors.highlightedColor=colors.selectedColor=colors.pressedColor=new Color(1,1,1,.07f);
            hover.colors=colors; hover.navigation=new Navigation{mode=Navigation.Mode.None};
            Box(line.transform,"Rule",new Color(1,1,1,.09f),0,0,1,.017f);
            RectTransform Bar(bool first)
            {
                var rail=Box(line.transform,"Track",new Color(1,1,1,.12f),first?.195f:.705f,.46f,.1f,.08f);
                var fill=Box(rail.transform,"Share",first?Color.cyan:new Color(1,.5f,.3f));
                fill.rectTransform.pivot=new Vector2(first?1:0,.5f);
                (first?home:away).Add(fill); return fill.rectTransform;
            }
            rows.Add(new AuroraReport.Row{home=left,away=right,left=Bar(true),right=Bar(false)});
        }
        a.homeAccents=home.ToArray(); a.awayAccents=away.ToArray(); a.comparisons=rows.ToArray();
        foreach(string name in new[]{"ReportTabs","TeamFilters"})
        {
            var bar=Rect(c,name); bar.sizeDelta=new Vector2(0,51);
            var group=bar.GetComponent<HorizontalLayoutGroup>(); group.spacing=12;
            group.padding=new RectOffset(240,240,0,0);
        }
        foreach(string name in new[]{"TopPerformers","Luck","Pitch","Ratings"})
        {
            var page=Rect(c,name);
            var surface=page.GetComponent<Image>()??page.gameObject.AddComponent<Image>();
            surface.color=ink; surface.raycastTarget=false;
            var group=page.GetComponent<VerticalLayoutGroup>();
            if(group) group.padding=new RectOffset(100,100,10,10);
            foreach(var t in page.GetComponentsInChildren<TMP_Text>(true))
            {
                if(t.GetComponentInParent<TMP_Dropdown>(true)||t.name=="Number") continue;
                t.font=body; t.color=t.name.Contains("Heading")?mint:Color.white;
            }
            if(name=="TopPerformers")
                foreach(var row in page.Find("PlayerRows").GetComponentsInChildren<Image>(true))
                    row.color=new Color(1,1,1,.05f);
        }
        var footer=Box(p,"Footer",ink,0,0,1,.074f);
        Caption(footer.transform,"COUNTER ATTACK",.76f,0,.22f,1);
        var menu=root.GetComponentsInChildren<Button>(true).First(b=>b.name=="BackToMainMenuButton");
        menu.transform.SetParent(footer.transform,false); Place(menu.transform,.03f,.17f,.19f,.66f);
        var paging=Rect(p,"Paging"); paging.SetParent(footer.transform,false);
        Place(paging,.26f,.17f,.48f,.66f);
        foreach(var t in paging.GetComponentsInChildren<TMP_Text>(true)) Style(t,17);
        var sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        foreach(var b in root.GetComponentsInChildren<Button>(true))
        {
            if(!b.image||b.GetComponentInParent<PostMatchPitchMarker>(true)||b.name.StartsWith("RatingRow")) continue;
            b.image.sprite=sprite; b.image.type=Image.Type.Sliced;
            b.image.pixelsPerUnitMultiplier=.25f;
            b.image.color=new Color(.22f,.21f,.33f,.92f);
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=new Color(.9f,.9f,.95f,1);
            colors.highlightedColor=colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.7f,.9f,.9f,1);
            b.navigation=Navigation.defaultNavigation;
            colors.disabledColor=new Color(.7f,.7f,.7f,.42f);
            b.colors=colors;
            foreach(var t in b.GetComponentsInChildren<TMP_Text>(true)) Style(t,18);
        }
    }

    // Serialized examples are overwritten by EndGamePanelManager before it activates the report.
    static void Preview(GameObject root)
    {
        var a=root.GetComponent<AuroraReport>();
        var c=a.scroll.content;
        c.GetComponent<VerticalLayoutGroup>().childControlHeight=true;
        foreach(string page in new[]{"TopPerformers","Pitch","Luck","Ratings"})
            c.Find(page).GetComponent<ContentSizeFitter>().enabled=false;
        a.header.GetComponent<LayoutElement>().preferredHeight=224;
        c.Find("StatsGrid").GetComponent<LayoutElement>().preferredHeight=612;
        c.Find("ReportTabs").GetComponent<LayoutElement>().preferredHeight=51;
        c.Find("TeamFilters").GetComponent<LayoutElement>().preferredHeight=51;
        foreach(string name in new[]{"TopPerformers","TeamFilters","Pitch","Luck","Ratings"})
            c.Find(name).gameObject.SetActive(false);
        c.Find("StatsGrid").gameObject.SetActive(true);
        c.Find("ReportTabs").gameObject.SetActive(true);
        a.panel.Find("Footer/Paging").gameObject.SetActive(false);
        a.header.Find("ScoreRow/HomeTeamText").GetComponent<TMP_Text>().text="Inverness Caledonian Thistle";
        a.header.Find("ScoreRow/AwayTeamText").GetComponent<TMP_Text>().text="Aurora F.C.";
        a.header.Find("ScoreRow/Title").GetComponent<TMP_Text>().text="FULL TIME";
        a.score.text="3 - 2";
        a.message.text="";
        a.homeScorers.text="Fraser 12', 76'\nRoss 41'";
        a.awayScorers.text="Vega 27'\nSilva 64'";
        var tab=c.Find("ReportTabs/MatchStatsTab");
        tab.GetComponent<Image>().color=mint;
        tab.GetComponentInChildren<TMP_Text>(true).color=ink;
        foreach(var g in a.homeAccents) g.color=new Color32(96,220,255,255);
        foreach(var g in a.awayAccents) g.color=new Color32(255,144,108,255);
        string[] home={"12/2.64","7/4","2/3","3","48/39","8/6/4","358","54%","17/10","11/5","2/0","0/2","8.36/9","5.24/6","6.47/7"};
        string[] away={"9/1.87","4/3","1/3","2","43/35","7/5/3","331","46%","17/7","11/6","1/0","1/3","9.14/8","4.12/3","5.28/5"};
        float First(string value) => float.Parse(value.Split('/')[0].TrimEnd('%'),System.Globalization.CultureInfo.InvariantCulture);
        for(int i=0;i<a.comparisons.Length;i++)
        {
            var row=a.comparisons[i];
            row.home.text=home[i]; row.away.text=away[i];
            float share=First(home[i])/(First(home[i])+First(away[i]));
            row.left.localScale=new Vector3(share,1,1);
            row.right.localScale=new Vector3(1-share,1,1);
        }
        foreach(var t in c.Find("StatsGrid/HomeStats").GetComponentsInChildren<TMP_Text>(true))
            if(!a.comparisons.Any(row=>row.home==t)) t.text="";
        foreach(var t in c.Find("StatsGrid/AwayStats").GetComponentsInChildren<TMP_Text>(true))
            if(!a.comparisons.Any(row=>row.away==t)) t.text="";
    }

    // Leave room for TMP dropdowns (30000) and their click blockers (29999).
    static void Finish(GameObject root, Button reference)
    {
        var canvas=root.GetComponent<Canvas>(); if(!canvas) canvas=root.AddComponent<Canvas>();
        // Inactive panels have no registered parent Canvas during authoring.
        var serialized=new SerializedObject(canvas);
        serialized.FindProperty("m_OverrideSorting").boolValue=true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        canvas.sortingOrder=29998;
        canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1 |
            AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.Normal |
            AdditionalCanvasShaderChannels.Tangent;
        if(!root.GetComponent<GraphicRaycaster>()) root.AddComponent<GraphicRaycaster>();

        var button=root.transform.Find("RecapPanel/Footer/BackToMainMenuButton").GetComponent<Button>();
        if(button.image.sprite==reference.image.sprite && button.transform.Find("ArrowPanel")
            && button.GetComponentInChildren<TMP_Text>(true).font==reference.GetComponentInChildren<TMP_Text>(true).font) return;
        var rect=button.image.rectTransform;
        Place(rect,.025f,.5f,0,0);
        rect.pivot=new Vector2(0,.5f);
        rect.sizeDelta=reference.image.rectTransform.rect.size;
        rect.localScale=Vector3.one*.64f;
        button.image.sprite=reference.image.sprite;
        button.image.color=reference.image.color;
        button.image.type=reference.image.type;
        button.image.pixelsPerUnitMultiplier=reference.image.pixelsPerUnitMultiplier;
        button.transition=reference.transition;
        button.animationTriggers=reference.animationTriggers;
        var animator=button.GetComponent<Animator>(); if(!animator) animator=button.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController=reference.GetComponent<Animator>().runtimeAnimatorController;
        animator.updateMode=AnimatorUpdateMode.UnscaledTime;

        // Preserve the actual button, its serialized reference and its click handler.
        foreach(Transform child in reference.transform)
        {
            Transform old=rect.Find(child.name);
            if(!old && child.name=="Text (TMP)") old=rect.Find("Text");
            if(old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var copy=UnityEngine.Object.Instantiate(child.gameObject,rect,false);
            copy.name=child.name;
        }
    }

    public static string FinishRoom()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.name!="Room"||scene.isDirty||EditorApplication.isPlaying) return "Blocked";
        var root=GameObject.Find("MainCanvas").transform.Find("EndGamePanel").gameObject;
        var reference=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include)
            .Single(b=>b.name=="BackToMainMenuButton" && b.transform.parent.name=="MenuCard_Pause");
        var path=PostMatchReportEditorTools.PrefabPath;
        var prefab=PrefabUtility.LoadPrefabContents(path);
        try { Finish(prefab,reference); PrefabUtility.SaveAsPrefabAsset(prefab,path); }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        root.SetActive(false);
        Finish(root,reference);
        EditorSceneManager.MarkSceneDirty(scene);
        return "saved "+EditorSceneManager.SaveScene(scene)+" size "+reference.image.rectTransform.rect.size;
    }

    public static string Run()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.name!="Room"||scene.isDirty||EditorApplication.isPlaying) return "Blocked "+scene.name+" dirty="+scene.isDirty;
        body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Poppins/Poppins-Medium SDF.asset");
        display=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Anton SDF.asset");
        if(!body||!display) return "missing fonts";
        string path=PostMatchReportEditorTools.PrefabPath;
        var prefab=PrefabUtility.LoadPrefabContents(path);
        try { Apply(prefab); Preview(prefab); PrefabUtility.SaveAsPrefabAsset(prefab,path); }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        var go=GameObject.Find("MainCanvas").transform.Find("EndGamePanel").gameObject;
        Apply(go); Preview(go);
        go.SetActive(false);
        Selection.activeGameObject=go;
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) return "Save failed";
        return FinishRoom();
    }
}
