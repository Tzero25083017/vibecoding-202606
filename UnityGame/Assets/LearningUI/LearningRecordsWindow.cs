using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WordRpg.LearningUI
{
    /// <summary>Read-only menu view over WordJudge's existing records. Only 20 reusable list rows are created.</summary>
    public sealed class LearningRecordsWindow : MonoBehaviour
    {
        private const int PageSize=20;
        private enum Filter { All, Unlearned, Learning, Reviewing, Weak, Mastered }
        private OpeningManager menu;
        private WordJudge source;
        private GameObject root;
        private Button menuEntry, previous, next;
        private TextMeshProUGUI summary, progressLabel, pageLabel, emptyLabel, title;
        private RectTransform content, progressFill;
        private ScrollRect scroll;
        private readonly List<Row> rows=new List<Row>();
        private readonly List<int> filtered=new List<int>();
        private readonly List<Button> filters=new List<Button>();
        private WordJudge.LearningRecordSnapshot snapshot;
        private Filter filter;
        private int page;
        private bool initialized;
        public WordJudge.LearningLanguage RecordLanguage { get; private set; }=WordJudge.LearningLanguage.English;
        private static readonly Color Panel=new Color(.055f,.04f,.09f,.99f);
        private static readonly Color ButtonBackground=new Color(.17f,.11f,.25f,1f);
        private sealed class Row { public GameObject root; public TextMeshProUGUI title, details; }

        public void Initialize(OpeningManager owner,WordJudge records)
        {
            if(initialized || owner==null || records==null)return;
            initialized=true;menu=owner;source=records;
            var parent=menu.menuUI.transform.Find("MainMenuRows");
            if(parent==null)parent=menu.menuUI.transform;
            var existing=parent.Find("LearningRecordButton");
            if(existing!=null)return;
            var template=parent.Find("StartButton")?.GetComponent<Button>();
            menuEntry=MakeButton(parent,"LearningRecordButton","学習記録（LEARNING RECORD）",menu.OpenLearningRecords);
            var size=menuEntry.gameObject.AddComponent<LayoutElement>();
            size.minWidth=size.preferredWidth=420;size.minHeight=size.preferredHeight=64;size.flexibleWidth=size.flexibleHeight=0;
            if(template!=null)
            {
                menuEntry.colors=template.colors;menuEntry.transition=Selectable.Transition.ColorTint;
                var image=menuEntry.GetComponent<Image>();var original=template.GetComponent<Image>();
                if(original!=null){image.color=original.color;image.sprite=original.sprite;image.type=original.type;image.material=original.material;}
                var border=menuEntry.GetComponent<Outline>();var originalBorder=template.GetComponent<Outline>();
                if(originalBorder!=null){border.effectColor=originalBorder.effectColor;border.effectDistance=originalBorder.effectDistance;}
            }
            var caption=menuEntry.GetComponentInChildren<TMP_Text>();caption.enableAutoSizing=true;caption.fontSizeMin=18;caption.fontSizeMax=28;
            caption.textWrappingMode=TextWrappingModes.NoWrap;
            var exit=parent.Find("ExitButton");if(exit!=null)menuEntry.transform.SetSiblingIndex(exit.GetSiblingIndex());
            var layout=parent.GetComponent<VerticalLayoutGroup>();
            if(layout!=null)
            {
                float height=layout.padding.vertical;int count=0;
                foreach(Transform child in parent)
                {
                    var element=child.GetComponent<LayoutElement>();
                    if(!child.gameObject.activeSelf || (element!=null && element.ignoreLayout))continue;
                    if (!(child is RectTransform childRect)) continue;
                    height+=Mathf.Max(64,LayoutUtility.GetPreferredHeight(childRect));count++;
                }
                height+=Mathf.Max(0,count-1)*layout.spacing;
                ((RectTransform)parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            }
        }

        public void Show()
        {
            if(!initialized || menu.gameRoot.activeInHierarchy)return;
            if(root==null)Build();
            menu.menuUI.SetActive(false);root.SetActive(true);root.transform.SetAsLastSibling();
            RecordLanguage=WordJudge.LearningLanguage.English;
            Refresh();
        }
        // Reserved data-filter entry point; there is no Japanese learning mode or language selector here.
        public void SetLanguageFilter(WordJudge.LearningLanguage language)
        {
            RecordLanguage=language;
            if(root!=null && root.activeSelf)Refresh();
        }
        public void Hide(bool returnToMenu)
        {
            if(root!=null)
            {
                var events=EventSystem.current;
                if(events!=null && events.currentSelectedGameObject!=null && events.currentSelectedGameObject.transform.IsChildOf(root.transform))events.SetSelectedGameObject(null);
                root.SetActive(false);
            }
            if(returnToMenu && menu!=null)menu.ReturnToMenuFromEquipment();
        }
        private void OnDisable(){Hide(false);}
        private void OnDestroy()
        {
            if(root!=null)Destroy(root);
            if(menuEntry!=null)Destroy(menuEntry.gameObject);
        }

        private void Build()
        {
            var canvas=menu.menuUI.GetComponentInParent<Canvas>();
            root=new GameObject("LearningRecordsWindow",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            root.layer=canvas.gameObject.layer;root.transform.SetParent(canvas.transform,false);
            Stretch(root.GetComponent<RectTransform>(),Vector2.zero,Vector2.zero);
            root.GetComponent<Image>().color=new Color(.015f,.015f,.035f,.96f);
            var panel=Box(root.transform,"Panel",Panel);Stretch(panel,new Vector2(48,40),new Vector2(-48,-40));
            title=TopLabel(panel,"学習記録（LEARNING RECORD）",24,16,190,48,30);
            var back=MakeButton(panel,"Back","戻る",()=>Hide(true));
            var backRect=(RectTransform)back.transform;backRect.anchorMin=backRect.anchorMax=backRect.pivot=new Vector2(1,1);
            backRect.sizeDelta=new Vector2(140,44);backRect.anchoredPosition=new Vector2(-24,-18);
            summary=TopLabel(panel,"",24,82,24,104,23);
            var bar=Box(panel,"LearningProgressBar",new Color(.15f,.12f,.2f));Top(bar,24,198,24,18);
            progressFill=Box(bar,"Fill",new Color(.4f,.7f,.57f));Stretch(progressFill,Vector2.zero,Vector2.zero);progressFill.GetComponent<Image>().raycastTarget=false;
            progressLabel=TopLabel(panel,"",24,222,24,30,20);
            var filterRow=Rect(panel,"Filters");Top(filterRow,24,262,24,44);
            var horizontal=filterRow.gameObject.AddComponent<HorizontalLayoutGroup>();horizontal.spacing=10;
            horizontal.childControlWidth=horizontal.childControlHeight=true;horizontal.childForceExpandWidth=true;horizontal.childForceExpandHeight=false;
            string[] names={"すべて","未学習","学習中","復習中","苦手","習得済み"};
            for(int i=0;i<names.Length;i++)
            {
                Filter choice=(Filter)i;
                var button=MakeButton(filterRow,"Filter_"+i,names[i],()=>{filter=choice;page=0;ApplyFilter();});
                var element=button.gameObject.AddComponent<LayoutElement>();element.minWidth=80;element.flexibleWidth=1;element.preferredHeight=44;
                filters.Add(button);
            }
            var list=Box(panel,"WordList",new Color(.075f,.055f,.12f));
            Stretch(list,new Vector2(24,92),new Vector2(-24,-324));
            list.GetComponent<Image>().raycastTarget=true; // Let the existing EventSystem deliver wheel/drag events to ScrollRect.
            scroll=list.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;
            var viewport=Rect(list,"Viewport");Stretch(viewport,Vector2.zero,Vector2.zero);viewport.gameObject.AddComponent<RectMask2D>();
            content=Rect(viewport,"Content");content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            scroll.viewport=viewport;scroll.content=content;
            for(int i=0;i<PageSize;i++)
            {
                var row=Box(content,"WordRow_"+i,new Color(.1f,.075f,.155f));Top(row,8,8+i*114,8,106);
                var heading=TopLabel(row,"",14,6,14,32,22);heading.richText=false;
                heading.enableAutoSizing=true;heading.fontSizeMin=16;heading.fontSizeMax=22;
                heading.textWrappingMode=TextWrappingModes.NoWrap;heading.overflowMode=TextOverflowModes.Ellipsis;
                var details=TopLabel(row,"",14,40,14,60,18);details.richText=false;
                details.enableAutoSizing=true;details.fontSizeMin=15;details.fontSizeMax=18;
                rows.Add(new Row{root=row.gameObject,title=heading,details=details});
            }
            emptyLabel=Label(list,"表示する単語がありません。",22);Stretch(emptyLabel.rectTransform,new Vector2(12,12),new Vector2(-12,-12));emptyLabel.alignment=TextAlignmentOptions.Center;
            var footer=Rect(panel,"Pagination");footer.anchorMin=new Vector2(0,0);footer.anchorMax=new Vector2(1,0);footer.pivot=new Vector2(.5f,0);footer.anchoredPosition=new Vector2(0,24);footer.sizeDelta=new Vector2(-48,44);
            previous=MakeButton(footer,"Previous","前のページ",()=>ChangePage(-1));Side(previous.transform as RectTransform,false);
            next=MakeButton(footer,"Next","次のページ",()=>ChangePage(1));Side(next.transform as RectTransform,true);
            pageLabel=Label(footer,"",21);Stretch(pageLabel.rectTransform,new Vector2(210,0),new Vector2(-210,0));pageLabel.alignment=TextAlignmentOptions.Center;
            root.SetActive(false);
        }

        private void Refresh()
        {
            snapshot=source.GetLearningRecordSnapshot(RecordLanguage);
            title.text="学習記録（LEARNING RECORD） — "+(RecordLanguage==WordJudge.LearningLanguage.English?"英語":"日本語");
            int[] counts=new int[4];
            foreach(var word in snapshot.availableWords)counts[Mathf.Clamp((int)word.State,0,3)]++;
            long reviewCount=snapshot.independentCorrect+snapshot.independentIncorrect;
            string accuracy=reviewCount>0?(100d*snapshot.independentCorrect/reviewCount).ToString("0.#")+"%":"—";
            summary.text=$"利用可能な単語（解放済み）：{snapshot.availableWords.Count}語　　累計学習：{snapshot.cumulativeLearnedWords}語\n未学習：{counts[0]}　 学習中：{counts[1]}　 復習中：{counts[2]}　 習得済み：{counts[3]}\nBoss独立復習正答率：{accuracy}";
            int learned=counts[1]+counts[2]+counts[3];float ratio=snapshot.availableWords.Count>0?(float)learned/snapshot.availableWords.Count:0;
            progressFill.anchorMax=new Vector2(ratio,1);progressFill.offsetMin=progressFill.offsetMax=Vector2.zero;
            progressLabel.text=$"学習進捗：{learned} / {snapshot.availableWords.Count}語（{ratio*100:0.#}%）";
            page=0;ApplyFilter();
        }
        private void ApplyFilter()
        {
            filtered.Clear();
            for(int i=0;i<snapshot.availableWords.Count;i++)
            {
                var word=snapshot.availableWords[i];bool include=filter==Filter.All ||
                    (filter==Filter.Unlearned && word.State==WordJudge.MasteryState.Unlearned) ||
                    (filter==Filter.Learning && word.State==WordJudge.MasteryState.Learning) ||
                    (filter==Filter.Reviewing && word.State==WordJudge.MasteryState.Reviewing) ||
                    (filter==Filter.Mastered && word.State==WordJudge.MasteryState.Mastered) ||
                    (filter==Filter.Weak && word.LastReviewResult==WordJudge.IndependentReviewResult.Incorrect);
                if(include)filtered.Add(i);
            }
            for(int i=0;i<filters.Count;i++)filters[i].GetComponent<Image>().color=(int)filter==i?new Color(.3f,.22f,.4f):ButtonBackground;
            RenderPage();
        }
        private void ChangePage(int delta){page+=delta;RenderPage();}
        private void RenderPage()
        {
            int pages=Mathf.Max(1,(filtered.Count+PageSize-1)/PageSize);page=Mathf.Clamp(page,0,pages-1);
            int visible=Mathf.Min(PageSize,Mathf.Max(0,filtered.Count-page*PageSize));
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];row.root.SetActive(i<visible);if(i>=visible)continue;
                var word=snapshot.availableWords[filtered[page*PageSize+i]];
                if(word.State==WordJudge.MasteryState.Unlearned)
                {row.title.text="？？？　｜　未学習";row.details.text="学習すると詳細が表示されます。";continue;}
                row.title.text=$"{word.English}　—　{(string.IsNullOrWhiteSpace(word.Japanese)?"日本語訳未設定":word.Japanese)}　｜　{StateLabel(word.State)}";
                row.details.text=$"通常学習：{word.LearningCount}回　　独立復習 正解：{word.ReviewCorrect}回 / 不正解：{word.ReviewIncorrect}回　　連続正解：{word.ConsecutiveCorrect}回\n最終学習：{FormatTime(word.LastLearnedAtUtc)}";
            }
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,visible*114+8);content.anchoredPosition=Vector2.zero;scroll.verticalNormalizedPosition=1;
            emptyLabel.gameObject.SetActive(visible==0);previous.interactable=page>0;next.interactable=page<pages-1;
            pageLabel.text=$"{page+1} / {pages}ページ（{filtered.Count}語）";
        }
        private static string StateLabel(WordJudge.MasteryState state)
        {switch(state){case WordJudge.MasteryState.Learning:return "学習中";case WordJudge.MasteryState.Reviewing:return "復習中";case WordJudge.MasteryState.Mastered:return "習得済み";default:return "未学習";}}
        private static string FormatTime(long utc)
        {
            if(utc<=0)return "—";
            try{return DateTimeOffset.FromUnixTimeSeconds(utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm");}
            catch(ArgumentOutOfRangeException){return "—";}
        }
        private static RectTransform Rect(Transform parent,string name)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;go.transform.SetParent(parent,false);return go.GetComponent<RectTransform>();
        }
        private static void Stretch(RectTransform rect,Vector2 min,Vector2 max)
        {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=min;rect.offsetMax=max;}
        private static void Top(RectTransform rect,float left,float top,float right,float height)
        {rect.anchorMin=new Vector2(0,1);rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(-left-right,height);rect.anchoredPosition=new Vector2((left-right)/2,-top);}
        private static void Side(RectTransform rect,bool right)
        {rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(right?1:0,.5f);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(190,44);}
        private static RectTransform Box(Transform parent,string name,Color color)
        {var rect=Rect(parent,name);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return rect;}
        private static TextMeshProUGUI Label(Transform parent,string text,float size)
        {
            var rect=Rect(parent,"Label");rect.gameObject.AddComponent<CanvasRenderer>();var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
            OpeningManager.SupportJapanese(label);label.text=text;label.fontSize=size;label.raycastTarget=false;label.color=new Color(.95f,.93f,1);label.alignment=TextAlignmentOptions.TopLeft;return label;
        }
        private static TextMeshProUGUI TopLabel(Transform parent,string text,float left,float top,float right,float height,float size)
        {var label=Label(parent,text,size);Top(label.rectTransform,left,top,right,height);return label;}
        private static Button MakeButton(Transform parent,string name,string caption,UnityAction action)
        {
            var rect=Box(parent,name,ButtonBackground);rect.sizeDelta=new Vector2(420,64);
            rect.GetComponent<Image>().raycastTarget=true;
            var border=rect.gameObject.AddComponent<Outline>();border.effectColor=new Color(.55f,.42f,.68f);border.effectDistance=new Vector2(2,-2);
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();button.onClick.AddListener(action);
            var label=Label(rect,caption,24);Stretch(label.rectTransform,new Vector2(12,4),new Vector2(-12,-4));label.alignment=TextAlignmentOptions.Center;
            return button;
        }
    }
}
