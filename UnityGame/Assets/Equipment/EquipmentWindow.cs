using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using WordRpg.Combat;
using WordRpg.Magic;
using WordRpg.EquipmentData;

namespace WordRpg.EquipmentUI
{
    /// <summary>Menu-only equipment view; inventory ownership and saving stay in GachaSystem.</summary>
    public sealed partial class EquipmentWindow : MonoBehaviour
    {
        private OpeningManager menu;
        private GachaSystem model;
        private GameObject root;
        private TMP_FontAsset font;
        private RectTransform grid;
        private ScrollRect scroll;
        private TextMeshProUGUI detailText, gridMessage;
        private readonly TextMeshProUGUI[] totalValues = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] comparisonValues = new TextMeshProUGUI[4];
        private GameObject comparisonPanel, itemStatsPanel;
        private readonly TextMeshProUGUI[] itemValues = new TextMeshProUGUI[4];
        private Button equipButton, removeButton;
        private static readonly GachaSystem.EquipmentSlot[] VisibleSlots = { GachaSystem.EquipmentSlot.Weapon, GachaSystem.EquipmentSlot.Head, GachaSystem.EquipmentSlot.UpperBody, GachaSystem.EquipmentSlot.LowerBody, GachaSystem.EquipmentSlot.Necklace };
        private readonly SlotView[] slots = new SlotView[5];
        private readonly Button[] filters = new Button[6];
        private int filter = -1, selected = -1;
        private GachaSystem.EquipmentSlot selectedSlot;
        private Image portrait, previewStaff, detailIcon;
        private RectTransform portraitArea;
        private PlayerAttack player;
        private MagicEquipmentBridge magic;
        private Sprite[] idleFrames;
        private Vector2[] idleHands;
        private float idleFps = 6;
        private bool initialized;
        private static readonly Color PanelColor = new Color(.055f,.04f,.09f,.99f);
        private static readonly Color ButtonColor = new Color(.17f,.11f,.25f,1f);
        private sealed class SlotView { public Button button; public Image icon; public TextMeshProUGUI text, glyph; public Outline border; }

        public void Initialize(OpeningManager owner, GachaSystem system)
        {
            if (initialized || owner == null || system == null) return;
            initialized = true; menu = owner; model = system;
            var reference = menu.menuUI.GetComponentInChildren<TMP_Text>(true);
            font = system.uiFont != null ? system.uiFont : reference != null ? reference.font : TMP_Settings.defaultFontAsset;
            var game = menu.gameRoot.GetComponentInChildren<WordJudge>(true);
            upgradeProgressSource=game;
            player = game != null ? game.playerAttack : null;
            magic = player != null ? player.GetComponent<MagicEquipmentBridge>() : null;
            if (player != null && player.characterPresentation != null && player.characterPresentation.animations != null)
            {
                var animation = player.characterPresentation.animations;
                idleFrames = animation.idle; idleHands = animation.idleHands; idleFps = animation.idleFps;
            }
            Transform gachaEntry = menu.menuUI.transform.Find("EquipmentGachaButton");
            if (gachaEntry != null)
            {
                var rect = gachaEntry.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(-155,70); rect.sizeDelta = new Vector2(280,55);
                var label = gachaEntry.GetComponentInChildren<TMP_Text>(true);
                if (label != null) { label.text = "ガチャ"; OpeningManager.SupportJapanese(label); }
            }
            // The existing Gacha entry remains intact. This independent button opens only this window.
            var entry = MakeButton(menu.menuUI.transform,"EquipmentManagementButton","装備",new Vector2(155,70),new Vector2(280,55),menu.OpenEquipmentManagement,true);
            entry.transform.SetAsLastSibling();
            ConfigureMainMenu(entry, gachaEntry != null ? gachaEntry.GetComponent<Button>() : null);
            model.InventoryChanged += OnInventoryChanged;
        }

        private void ConfigureMainMenu(Button equipmentEntry, Button gachaEntry)
        {
            var startTransform=menu.menuUI.transform.Find("StartButton");
            var helpTransform=menu.menuUI.transform.Find("HowToPlayButton");
            var exitTransform=menu.menuUI.transform.Find("ExitButton");
            if(startTransform==null || helpTransform==null || exitTransform==null || gachaEntry==null)return;
            var start=startTransform.GetComponent<Button>();
            var help=helpTransform.GetComponent<Button>();
            var exit=exitTransform.GetComponent<Button>();
            if(start==null || help==null || exit==null)return;
            // MenuUI was a 100x100 container: percent widths compressed the buttons.
            // Stretch this menu-only container; leave the shared Canvas Scaler untouched.
            var menuRect=(RectTransform)menu.menuUI.transform;
            foreach(var layout in menuRect.GetComponents<LayoutGroup>())layout.enabled=false;
            foreach(var fit in menuRect.GetComponents<ContentSizeFitter>())fit.enabled=false;
            menuRect.anchorMin=Vector2.zero;menuRect.anchorMax=Vector2.one;
            menuRect.offsetMin=menuRect.offsetMax=Vector2.zero;
            menuRect.localScale=Vector3.one;
            var rows=Rect(menu.menuUI.transform,"MainMenuRows",Vector2.zero,new Vector2(420,384),true);
            rows.anchorMin=rows.anchorMax=new Vector2(.5f,.62f);
            var vertical=rows.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.spacing=16;vertical.childAlignment=TextAnchor.MiddleCenter;
            vertical.childControlWidth=vertical.childControlHeight=true;
            vertical.childForceExpandWidth=vertical.childForceExpandHeight=false;
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=Color.white;colors.highlightedColor=new Color(1.18f,1.12f,1.25f);
            colors.pressedColor=new Color(.72f,.65f,.82f);colors.selectedColor=Color.white;
            colors.fadeDuration=.1f;
            Button[] buttons={start,help,gachaEntry,equipmentEntry,exit};
            string[] captions={"GAME START","HOW TO PLAY","GACHA","EQUIPMENT","EXIT GAME"};
            for(int i=0;i<buttons.Length;i++)
            {
                var button=buttons[i];button.transform.SetParent(rows,false);
                var rect=(RectTransform)button.transform;rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
                foreach(var fit in button.GetComponents<ContentSizeFitter>())fit.enabled=false;
                foreach(var layout in button.GetComponents<LayoutGroup>())layout.enabled=false;
                foreach(var fit in button.GetComponents<AspectRatioFitter>())fit.enabled=false;
                var size=button.GetComponent<LayoutElement>();if(size==null)size=button.gameObject.AddComponent<LayoutElement>();
                size.ignoreLayout=false;size.minWidth=size.preferredWidth=420;size.flexibleWidth=0;
                size.minHeight=size.preferredHeight=64;size.flexibleHeight=0;
                var image=button.GetComponent<Image>();if(image==null)image=button.gameObject.AddComponent<Image>();
                image.enabled=true;image.sprite=null;image.type=Image.Type.Simple;image.material=null;
                image.color=new Color(.17f,.11f,.25f,1f);image.raycastTarget=true;button.targetGraphic=image;
                button.transition=Selectable.Transition.ColorTint;button.colors=colors;
                var outline=button.GetComponent<Outline>();if(outline==null)outline=button.gameObject.AddComponent<Outline>();
                outline.enabled=true;outline.effectColor=new Color(.55f,.42f,.68f,1f);outline.effectDistance=new Vector2(2,-2);
                // Old hover triggers toggle a second overlapping caption. Use one caption + ColorTint.
                var hover=button.GetComponent<UnityEngine.EventSystems.EventTrigger>();if(hover!=null)hover.enabled=false;
                var label=button.GetComponentInChildren<TMP_Text>(true);
                foreach(var other in button.GetComponentsInChildren<TMP_Text>(true))
                    if(other!=label)other.gameObject.SetActive(false);
                if(label!=null)
                {
                    label.gameObject.SetActive(true);OpeningManager.SupportJapanese(label);label.text=captions[i];
                    label.fontSize=28;label.enableAutoSizing=false;label.color=new Color(.95f,.93f,1f,1f);
                    label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.NoWrap;
                    label.alignment=TextAlignmentOptions.Center;
                    var textRect=label.rectTransform;textRect.localScale=Vector3.one;textRect.localRotation=Quaternion.identity;
                    textRect.anchorMin=Vector2.zero;textRect.anchorMax=Vector2.one;
                    textRect.offsetMin=new Vector2(16,6);textRect.offsetMax=new Vector2(-16,-6);
                }
                button.transform.SetSiblingIndex(i);
            }
        }

        public void Show()
        {
            if (!initialized || !model.IsInitialized || menu.gameRoot.activeInHierarchy) return;
            if(upgradeProgressSource!=null)upgradeProgressSource.RefreshSharedEconomicProgress();
            if (root == null) BuildWindow();
            menu.menuUI.SetActive(false); root.SetActive(true); root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Hide(bool returnToMenu)
        {
            CancelEnhancementConfirmation();CloseMaterialInventory();
            if (root != null) root.SetActive(false);
            if (returnToMenu && menu != null) menu.ReturnToMenuFromEquipment();
        }

        private void OnDestroy()
        {
            if (model != null) model.InventoryChanged -= OnInventoryChanged;
            if (root != null) Destroy(root);
        }

        private void OnInventoryChanged()
        {
            if (root != null && root.activeInHierarchy) Refresh();
        }

        private void BuildWindow()
        {
            var canvas = menu.menuUI.GetComponentInParent<Canvas>();
            root = new GameObject("EquipmentManagementWindow",typeof(RectTransform),typeof(Image));
            root.transform.SetParent(canvas.transform,false); root.layer = canvas.gameObject.layer;
            var full = root.GetComponent<RectTransform>(); full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one;
            full.offsetMin = full.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(.015f,.015f,.035f,.95f);
            var panel = Box(root.transform,"装備ウィンドウ",Vector2.zero,new Vector2(1560,900),PanelColor,true);
            Label(panel,"装備",new Vector2(24,16),new Vector2(1000,45),32);
            MakeButton(panel,"Close","閉じる",new Vector2(1406,16),new Vector2(130,44),()=>Hide(true));
            var left = Box(panel,"プレイヤー",new Vector2(24,80),new Vector2(550,790),new Color(.075f,.055f,.12f));
            var right = Box(panel,"所持品",new Vector2(598,80),new Vector2(938,790),new Color(.075f,.055f,.12f));
            Label(left,"現在の装備",new Vector2(20,18),new Vector2(510,40),25);
            portraitArea = Rect(left,"PlayerPreview",new Vector2(115,155),new Vector2(320,320));
            portrait = Picture(portraitArea,"Character",Vector2.zero,new Vector2(320,320));
            previewStaff = Picture(portraitArea,"Staff",Vector2.zero,new Vector2(70,110));
            previewStaff.rectTransform.anchorMin = previewStaff.rectTransform.anchorMax = new Vector2(.5f,.5f);
            Vector2[] positions = { new Vector2(20,275),new Vector2(205,80),new Vector2(390,275),new Vector2(305,490),new Vector2(105,490) };
            for (int i=0;i<VisibleSlots.Length;i++)
            {
                var slot = VisibleSlots[i];
                Button button = MakeButton(left,"Slot_"+slot,"",positions[i],new Vector2(140,116),()=>SelectSlot(slot));
                var border = button.GetComponent<Outline>();
                Label(button.transform,GachaSystem.SlotName(slot),new Vector2(6,4),new Vector2(128,24),17,TextAlignmentOptions.Center);
                var icon = Picture(button.transform,"Icon",new Vector2(45,29),new Vector2(50,44));
                var glyph = Label(button.transform,Glyph(slot),new Vector2(45,29),new Vector2(50,44),30,TextAlignmentOptions.Center);
                var caption = Label(button.transform,"",new Vector2(6,79),new Vector2(128,31),14,TextAlignmentOptions.Center);
                caption.enableAutoSizing = true; caption.fontSizeMin = 10; caption.fontSizeMax = 14;
                slots[i] = new SlotView {button=button,icon=icon,text=caption,glyph=glyph,border=border};
            }
            Label(left,"合計能力値",new Vector2(25,654),new Vector2(500,34),24);
            string[] statNames = { "ATK", "DEF", "HP", "SPD" };
            for (int i=0;i<4;i++)
            {
                float x=25+(i%2)*250, y=700+(i/2)*36;
                SingleLine(Label(left,statNames[i],new Vector2(x,y),new Vector2(65,34),22));
                totalValues[i]=Label(left,"",new Vector2(x+70,y),new Vector2(165,34),23,TextAlignmentOptions.Right);
                SingleLine(totalValues[i]);
            }
            for(int i=0;i<filters.Length;i++)
            {
                int choice=i==0?-1:(int)VisibleSlots[i-1];
                filters[i]=MakeButton(right,"Filter_"+i,choice<0?"すべて":GachaSystem.SlotName((GachaSystem.EquipmentSlot)choice),new Vector2(12+i*152,16),new Vector2(144,40),()=>SetFilter(choice));
            }
            BuildGrid(right);
            var detail=Box(right,"装備詳細",new Vector2(570,70),new Vector2(350,620),PanelColor);
            detailIcon=Picture(detail,"Equipment Detail Icon",new Vector2(16,14),new Vector2(72,80));
            detailIcon.gameObject.SetActive(false);
            detailText=Label(detail,"装備を選択してください。",new Vector2(100,14),new Vector2(234,110),20);
            detailText.enableAutoSizing=true; detailText.fontSizeMin=15; detailText.fontSizeMax=20;
            itemStatsPanel=Rect(detail,"装備能力値",new Vector2(16,130),new Vector2(318,144)).gameObject;
            for(int i=0;i<4;i++)
            {
                SingleLine(Label(itemStatsPanel.transform,statNames[i],new Vector2(0,i*34),new Vector2(65,32),19));
                itemValues[i]=Label(itemStatsPanel.transform,"",new Vector2(75,i*34),new Vector2(230,32),20,TextAlignmentOptions.Right);
                SingleLine(itemValues[i]);
            }
            comparisonPanel=Rect(detail,"能力値比較",new Vector2(12,286),new Vector2(326,196)).gameObject;
            Label(comparisonPanel.transform,"現在 → 変更後（差分）",Vector2.zero,new Vector2(326,32),17);
            for(int i=0;i<4;i++)
            {
                SingleLine(Label(comparisonPanel.transform,statNames[i],new Vector2(0,36+i*36),new Vector2(48,34),18));
                comparisonValues[i]=Label(comparisonPanel.transform,"",new Vector2(50,36+i*36),new Vector2(276,34),19,TextAlignmentOptions.Right);
                SingleLine(comparisonValues[i]);
            }
            equipButton=MakeButton(detail,"Equip","装備する",new Vector2(16,493),new Vector2(318,48),EquipSelected);
            removeButton=MakeButton(detail,"Unequip","装備を外す",new Vector2(16,553),new Vector2(318,48),UnequipSelected);
            BuildEquipmentUpgradeUI(detail);
            MakeButton(right,"OpenEnhancement","強化・分解",new Vector2(12,710),new Vector2(264,46),FocusEquipmentUpgrade);
            MakeButton(right,"OpenMaterials","強化素材",new Vector2(294,710),new Vector2(264,46),ShowMaterialInventory);
            root.SetActive(false);
        }

        private void BuildGrid(Transform parent)
        {
            var container=Box(parent,"InventoryScroll",new Vector2(12,70),new Vector2(540,620),PanelColor);
            scroll=container.gameObject.AddComponent<ScrollRect>(); scroll.horizontal=false; scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped; scroll.scrollSensitivity=35;
            var viewport=Rect(container,"Viewport",Vector2.zero,new Vector2(540,620));
            viewport.gameObject.AddComponent<RectMask2D>();
            grid=Rect(viewport,"Content",Vector2.zero,new Vector2(540,0));
            grid.anchorMin=new Vector2(0,1); grid.anchorMax=Vector2.one; grid.pivot=new Vector2(.5f,1);
            grid.sizeDelta=Vector2.zero; grid.anchoredPosition=Vector2.zero;
            var layout=grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize=new Vector2(160,168); layout.spacing=new Vector2(12,12); layout.padding=new RectOffset(10,10,10,10);
            layout.constraint=GridLayoutGroup.Constraint.FixedColumnCount; layout.constraintCount=3;
            var fit=grid.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=viewport; scroll.content=grid;
            gridMessage=Label(container,"",new Vector2(16,250),new Vector2(508,70),22,TextAlignmentOptions.Center);
        }

        private void Refresh()
        {
            CombatStats stats=model.FinalStats;
            int[] totals={stats.ATK,stats.DEF,stats.MaxHP,stats.SPD};
            for(int i=0;i<4;i++)totalValues[i].text=totals[i].ToString();
            for(int i=0;i<VisibleSlots.Length;i++)
            {
                var item=model.GetEquipped(VisibleSlots[i]); var view=slots[i];
                view.border.effectColor=item!=null?RarityColor(item.rarity):new Color(.35f,.33f,.42f);
                view.text.text=item!=null?$"[{GachaSystem.RarityLabel(item.rarity)}] {GachaSystem.GetEquipmentName(item)}":"未装備";
                Sprite icon=Icon(item); EquipmentImages.Set(view.icon,icon); view.glyph.enabled=false;
                var frame=RarityVisualEffect.Bind(view.button.transform,item!=null?item.rarity:GachaSystem.Rarity.N,true);
                frame.gameObject.SetActive(item!=null); view.border.enabled=item==null;
            }
            for(int i=0;i<filters.Length;i++)filters[i].GetComponent<Image>().color=filter==(i==0?-1:(int)VisibleSlots[i-1])?new Color(.3f,.22f,.4f):ButtonColor;
            for(int i=grid.childCount-1;i>=0;i--){var child=grid.GetChild(i).gameObject;child.SetActive(false);Destroy(child);}
            int visible=0;
            for(int i=0;i<model.Inventory.Count;i++)
            {
                if(!model.TryGetEquipment(i,out var item) || (filter>=0 && (int)item.slot!=filter))continue;
                int index=i; visible++;
                var button=MakeButton(grid,"Inventory_"+i,"",Vector2.zero,new Vector2(160,168),()=>SelectItem(index));
                button.GetComponent<Outline>().effectColor=RarityColor(item.rarity);
                var icon=Picture(button.transform,"Icon",new Vector2(36,12),new Vector2(88,78)); Sprite art=Icon(item);EquipmentImages.Set(icon,art);
                RarityVisualEffect.Bind(button.transform,item.rarity,true);
                var name=Label(button.transform,$"[{GachaSystem.RarityLabel(item.rarity)}] {GachaSystem.GetEquipmentName(item)}\n{GachaSystem.SlotName(item.slot)}"+(model.IsEquipped(index)?"・装備中":""),new Vector2(7,93),new Vector2(146,68),17,TextAlignmentOptions.Center);
                name.enableAutoSizing=true;name.fontSizeMin=12;name.fontSizeMax=17;
                if(index==selected)button.GetComponent<Image>().color=new Color(.29f,.22f,.38f);
            }
            gridMessage.text=visible==0?"この部位の装備はありません。":"";
            LayoutRebuilder.MarkLayoutForRebuild(grid); RefreshDetails(); UpdatePreview(); RefreshMaterialInventory();
        }

        private void SelectSlot(GachaSystem.EquipmentSlot slot)
        {
            selectedSlot=slot;selected=model.GetEquippedIndex(slot);filter=(int)slot;scroll.verticalNormalizedPosition=1;Refresh();
        }
        private void SetFilter(int value){filter=value;selected=-1;scroll.verticalNormalizedPosition=1;Refresh();}
        private void SelectItem(int index){selected=index;if(model.TryGetEquipment(index,out var item))selectedSlot=item.slot;Refresh();}
        private void EquipSelected(){if(model.TryGetEquipment(selected,out var item))model.Equip(selected,item.slot);}
        private void UnequipSelected(){if(model.GetEquippedIndex(selectedSlot)==selected)model.Unequip(selectedSlot);}
        private void RefreshDetails()
        {
            if(!model.TryGetEquipment(selected,out var item))
            {
                detailText.text=selected<0 && filter>=0?$"{GachaSystem.SlotName((GachaSystem.EquipmentSlot)filter)}\n\n装備を選択してください。":"装備を選択してください。";
                detailIcon.gameObject.SetActive(false);
                comparisonPanel.SetActive(false);itemStatsPanel.SetActive(false);
                equipButton.interactable=removeButton.interactable=false;RefreshEquipmentUpgradeDetails();return;
            }
            detailIcon.gameObject.SetActive(true);EquipmentImages.Set(detailIcon,Icon(item));
            RarityVisualEffect.Bind(detailIcon.transform,item.rarity,true);
            comparisonPanel.SetActive(true);itemStatsPanel.SetActive(true);
            bool worn=model.GetEquippedIndex(item.slot)==selected;selectedSlot=item.slot;
            CombatStats before=model.FinalStats,after=worn?model.PreviewUnequip(item.slot):model.PreviewEquip(selected);
            string special=item.slot==GachaSystem.EquipmentSlot.Necklace?"\n特殊効果："+(string.IsNullOrWhiteSpace(item.specialEffectDescription)?"未設定":item.specialEffectDescription):"";
            detailText.text=$"<color=#{ColorUtility.ToHtmlStringRGB(RarityColor(item.rarity))}>[{GachaSystem.RarityLabel(item.rarity)}] {GachaSystem.GetEquipmentName(item)} +{item.enhancementLevel}</color>\n部位：{GachaSystem.SlotName(item.slot)}"+(worn?"（装備中）":"")+(item.isLocked?"（ロック中）":"")+
                special;
            int[] bonuses=CombatStats.EquipmentBonuses(item);
            for(int i=0;i<4;i++)itemValues[i].text=(bonuses[i]>=0?"+":"")+bonuses[i];
            comparisonValues[0].text=Delta(before.ATK,after.ATK);
            comparisonValues[1].text=Delta(before.DEF,after.DEF);
            comparisonValues[2].text=Delta(before.MaxHP,after.MaxHP);
            comparisonValues[3].text=Delta(before.SPD,after.SPD);
            equipButton.interactable=!worn && GachaSystem.IsActiveSlot(item.slot);removeButton.interactable=worn;
            RefreshEquipmentUpgradeDetails();
        }
        private static string Delta(int before,int after)
        {
            int change=after-before;string color=change>0?"65DD8A":change<0?"FF7373":"A5A0AE";
            return $"<nobr>{before} → <color=#{color}>{after}（{(change>0?"+":"")}{change}）</color></nobr>";
        }
        private static void SingleLine(TMP_Text label)
        {
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=label.fontSize;
            label.overflowMode=TextOverflowModes.Truncate;
        }
        private void Update(){if(root!=null && root.activeInHierarchy)UpdatePreview();}
        private void UpdatePreview()
        {
            if(portrait==null)return;
            int frame=idleFrames!=null && idleFrames.Length>0?(int)(Time.unscaledTime*Mathf.Max(1,idleFps))%idleFrames.Length:0;
            portrait.sprite=idleFrames!=null && idleFrames.Length>0?idleFrames[frame]:null;portrait.enabled=portrait.sprite!=null;
            var weapon=model.GetEquipped(GachaSystem.EquipmentSlot.Weapon);Sprite sprite=WeaponSprite(weapon);
            // The empty weapon slot is shown empty, while combat retains its existing default spell.
            previewStaff.sprite=sprite;previewStaff.enabled=weapon!=null && sprite!=null;
            if(!previewStaff.enabled)return;
            var rect=previewStaff.rectTransform;rect.pivot=new Vector2(sprite.pivot.x/sprite.rect.width,sprite.pivot.y/sprite.rect.height);
            float unit=320f/256f;Vector2 hand=idleHands!=null && idleHands.Length>0?idleHands[Mathf.Min(frame,idleHands.Length-1)]:new Vector2(148,190);
            rect.anchoredPosition=new Vector2((hand.x-128f)*unit,(128f-hand.y)*unit);
            rect.sizeDelta=sprite.rect.size*(50f/24f)*unit;rect.localRotation=Quaternion.Euler(0,0,-20);
        }
        private Sprite Icon(GachaSystem.Equipment item)=>model.GetCatalogIcon(item);
        private Sprite WeaponSprite(GachaSystem.Equipment item)
        {
            if(item==null)return null;
            Sprite configured=model.GetEquippedSprite(item);if(configured!=null)return configured;
            if(magic==null || magic.profiles==null)return null;
            MagicElement element=MagicElement.Fire;
            if(!string.IsNullOrEmpty(item.attackEffectId))
            {
                var parts=item.attackEffectId.Split('/');
                if(parts.Length==3 && parts[0]=="Magic" && Enum.TryParse(parts[1],out MagicElement parsed))element=parsed;
            }
            foreach(var profile in magic.profiles)if(profile!=null && profile.settings.element==element && (int)profile.settings.rarity==(int)item.rarity)return profile.settings.staffSprite;
            return null;
        }
        private static string Glyph(GachaSystem.EquipmentSlot slot)
        {
            switch(slot){case GachaSystem.EquipmentSlot.Head:return "頭";case GachaSystem.EquipmentSlot.UpperBody:return "上";
                case GachaSystem.EquipmentSlot.LowerBody:return "下";case GachaSystem.EquipmentSlot.Shoes:return "靴";case GachaSystem.EquipmentSlot.Necklace:return "飾";default:return "杖";}
        }
        private static Color RarityColor(GachaSystem.Rarity rarity)
        {
            switch(rarity){case GachaSystem.Rarity.R:return new Color(.25f,.55f,1);case GachaSystem.Rarity.SR:return new Color(.7f,.35f,.95f);
                case GachaSystem.Rarity.SSR:return new Color(1,.77f,.22f);default:return new Color(.56f,.56f,.6f);}
        }
        private RectTransform Rect(Transform parent,string name,Vector2 position,Vector2 size,bool centered=false)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=parent.gameObject.layer;go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=centered?new Vector2(.5f,.5f):new Vector2(0,1);
            rect.pivot=centered?new Vector2(.5f,.5f):new Vector2(0,1);rect.sizeDelta=size;rect.anchoredPosition=centered?position:new Vector2(position.x,-position.y);return rect;
        }
        private RectTransform Box(Transform parent,string name,Vector2 position,Vector2 size,Color color,bool centered=false)
        {
            var rect=Rect(parent,name,position,size,centered);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
            var border=rect.gameObject.AddComponent<Outline>();border.effectColor=new Color(.45f,.35f,.58f);border.effectDistance=new Vector2(2,-2);return rect;
        }
        private TextMeshProUGUI Label(Transform parent,string text,Vector2 position,Vector2 size,float fontSize,TextAlignmentOptions alignment=TextAlignmentOptions.TopLeft)
        {
            var rect=Rect(parent,"Label",position,size);var label=rect.gameObject.AddComponent<TextMeshProUGUI>();label.font=font;
            OpeningManager.SupportJapanese(label);label.text=text;label.fontSize=fontSize;label.color=new Color(.95f,.93f,1);label.alignment=alignment;label.raycastTarget=false;return label;
        }
        private Image Picture(Transform parent,string name,Vector2 position,Vector2 size)
        {
            var rect=Rect(parent,name,position,size);var image=rect.gameObject.AddComponent<Image>();image.preserveAspect=true;image.raycastTarget=false;return image;
        }
        private Button MakeButton(Transform parent,string name,string text,Vector2 position,Vector2 size,UnityAction action,bool centered=false)
        {
            var rect=Box(parent,name,position,size,ButtonColor,centered);var image=rect.GetComponent<Image>();image.raycastTarget=true;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;button.onClick.AddListener(action);
            var navigation=button.navigation;navigation.mode=Navigation.Mode.None;button.navigation=navigation;
            if(!string.IsNullOrEmpty(text))Label(rect,text,new Vector2(4,3),size-new Vector2(8,6),20,TextAlignmentOptions.Center);
            return button;
        }
    }
}
