using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WordRpg.EquipmentUI
{
    public sealed partial class EquipmentWindow
    {
        private WordJudge upgradeProgressSource;
        private ScrollRect equipmentDetailScroll;
        private GameObject materialInventoryRoot;
        private readonly TextMeshProUGUI[,] materialInventoryLabels=new TextMeshProUGUI[10,5];
        private Button enhanceButton,dismantleButton,lockButton;
        private TextMeshProUGUI enhancementPreview,enhancementCosts,upgradeMessage;
        private GameObject dismantleConfirmation;
        private TextMeshProUGUI dismantleConfirmationText;
        private string pendingDismantleInstance;
        private bool equipmentOperationBusy;
        private void BuildEquipmentUpgradeUI(RectTransform detail)
        {
            // Reuse the current detail panel and its contents; only add vertical scrolling.
            var oldChildren=new List<Transform>();foreach(Transform child in detail)oldChildren.Add(child);
            var viewport=Rect(detail,"DetailViewport",Vector2.zero,new Vector2(350,620));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            var content=Rect(viewport,"DetailContent",Vector2.zero,new Vector2(350,1050));
            foreach(var child in oldChildren)child.SetParent(content,false);
            var scroller=detail.gameObject.AddComponent<ScrollRect>();equipmentDetailScroll=scroller;
            scroller.horizontal=false;scroller.vertical=true;scroller.viewport=viewport;scroller.content=content;
            scroller.movementType=ScrollRect.MovementType.Clamped;scroller.scrollSensitivity=35;
            Label(content,"強化・分解",new Vector2(16,620),new Vector2(318,30),22);
            enhancementPreview=Label(content,"",new Vector2(16,658),new Vector2(318,105),17);
            enhancementCosts=Label(content,"",new Vector2(16,770),new Vector2(318,88),17);
            enhanceButton=MakeButton(content,"Enhance","強化する",new Vector2(16,867),new Vector2(152,42),EnhanceSelected);
            lockButton=MakeButton(content,"Lock","ロック",new Vector2(182,867),new Vector2(152,42),ToggleSelectedLock);
            dismantleButton=MakeButton(content,"Dismantle","分解する",new Vector2(16,920),new Vector2(318,42),RequestDismantleSelected);
            upgradeMessage=Label(content,"",new Vector2(16,974),new Vector2(318,66),16);
        }
        private static void ButtonCaption(Button button,string caption)
        {var text=button.GetComponentInChildren<TMP_Text>(true);if(text!=null)text.text=caption;}
        private void RefreshEquipmentUpgradeDetails()
        {
            if(enhanceButton==null)return;
            if(!model.TryGetEquipment(selected,out var item))
            {
                enhanceButton.interactable=dismantleButton.interactable=lockButton.interactable=false;
                enhancementPreview.text="装備を選択してください。";enhancementCosts.text=string.Empty;return;
            }
            var quote=model.GetEnhancementQuote(item.instanceId);
            string[] names={"ATK","DEF","HP","SPD"};
            var lines=new List<string>();
            for(int i=0;i<4;i++)lines.Add($"{names[i]}　{quote.currentValues[i]} → {quote.nextValues[i]}");
            enhancementPreview.text=$"+{quote.level} → +{System.Math.Min(50,quote.targetLevel)}\n"+string.Join("\n",lines);
            enhancementPreview.enableAutoSizing=true;enhancementPreview.fontSizeMin=14;enhancementPreview.fontSizeMax=17;
            enhancementCosts.text=!string.IsNullOrWhiteSpace(quote.materialBigMapId)?
                $"強化上限：+{quote.cap}\nゴールド：{quote.goldCost}（所持 {model.GetGold()}）\n{quote.materialName ?? "未設定の強化石"}：{quote.materialCost}（所持 {quote.materialOwned}）":quote.reason;
            enhanceButton.interactable=!equipmentOperationBusy && quote.allowed;
            lockButton.interactable=!equipmentOperationBusy;
            string blocked=model.GetDismantleBlockReason(item.instanceId);
            dismantleButton.interactable=!equipmentOperationBusy && blocked.Length==0;
            ButtonCaption(lockButton,item.isLocked?"ロック解除":"ロックする");
            ButtonCaption(dismantleButton,$"分解する（{model.Economy.GetDismantlePrice(item.rarity)}G）");
            upgradeMessage.text=(!quote.allowed?quote.reason+"\n":string.Empty)+blocked;
        }
        private void EnhanceSelected()
        {
            if(equipmentOperationBusy || !model.TryGetEquipment(selected,out var item))return;
            string message;
            equipmentOperationBusy=true;
            try{model.TryEnhanceEquipment(item.instanceId,item.enhancementLevel,out message);}
            finally{equipmentOperationBusy=false;}
            Refresh();upgradeMessage.text=message;
        }
        private void ToggleSelectedLock()
        {
            if(equipmentOperationBusy || !model.TryGetEquipment(selected,out var item))return;
            CancelEnhancementConfirmation();
            bool changed=model.SetEquipmentLocked(item.instanceId,!item.isLocked);
            Refresh();upgradeMessage.text=changed?(item.isLocked?"ロックを解除しました。":"装備をロックしました。"):"保存できませんでした。";
        }
        private void RequestDismantleSelected()
        {
            if(equipmentOperationBusy || !model.TryGetEquipment(selected,out var item))return;
            string blocked=model.GetDismantleBlockReason(item.instanceId);
            if(blocked.Length>0){upgradeMessage.text=blocked;return;}
            if(item.rarity!=GachaSystem.Rarity.SSR){DismantleInstance(item.instanceId,false);return;}
            if(dismantleConfirmation==null)BuildDismantleConfirmation();
            pendingDismantleInstance=item.instanceId;
            dismantleConfirmationText.text=$"SSR装備 +{item.enhancementLevel} を分解しますか？\n{GachaSystem.GetEquipmentName(item)}\n素材・強化費用は戻りません。\n獲得ゴールド：{model.Economy.GetDismantlePrice(item.rarity)}";
            dismantleConfirmation.SetActive(true);dismantleConfirmation.transform.SetAsLastSibling();
        }
        private void DismantleInstance(string id,bool confirmed)
        {
            if(equipmentOperationBusy)return;
            string message;bool succeeded;
            equipmentOperationBusy=true;
            try{succeeded=model.TryDismantleEquipment(id,confirmed,out message);}
            finally{equipmentOperationBusy=false;}
            if(succeeded)selected=-1;
            Refresh();upgradeMessage.text=message;
        }
        private void BuildDismantleConfirmation()
        {
            var overlay=Rect(root.transform,"SSRConfirmation",Vector2.zero,Vector2.zero,true);
            overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
            var background=overlay.gameObject.AddComponent<Image>();background.color=new Color(0,0,0,.7f);background.raycastTarget=true;
            dismantleConfirmation=overlay.gameObject;
            var panel=Box(overlay,"確認",Vector2.zero,new Vector2(500,270),PanelColor,true);
            dismantleConfirmationText=Label(panel,"",new Vector2(20,18),new Vector2(460,170),21);
            MakeButton(panel,"Confirm","分解する",new Vector2(20,205),new Vector2(220,44),()=>
            {string id=pendingDismantleInstance;CancelEnhancementConfirmation();DismantleInstance(id,true);});
            MakeButton(panel,"Cancel","キャンセル",new Vector2(260,205),new Vector2(220,44),CancelEnhancementConfirmation);
        }
        private void CancelEnhancementConfirmation()
        {pendingDismantleInstance=null;if(dismantleConfirmation!=null)dismantleConfirmation.SetActive(false);}
        private void FocusEquipmentUpgrade()
        {
            if(equipmentDetailScroll==null)return;
            equipmentDetailScroll.StopMovement();equipmentDetailScroll.verticalNormalizedPosition=0;
            RefreshEquipmentUpgradeDetails();
        }
        private void ShowMaterialInventory()
        {
            CancelEnhancementConfirmation();
            if(upgradeProgressSource!=null)upgradeProgressSource.RefreshSharedEconomicProgress();
            if(materialInventoryRoot==null)BuildMaterialInventory();
            materialInventoryRoot.SetActive(true);materialInventoryRoot.transform.SetAsLastSibling();
            RefreshMaterialInventory();
        }
        private void CloseMaterialInventory()
        {if(materialInventoryRoot!=null)materialInventoryRoot.SetActive(false);}
        private void BuildMaterialInventory()
        {
            var overlay=Rect(root.transform,"EnhancementStoneInventory",Vector2.zero,Vector2.zero,true);
            overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
            var background=overlay.gameObject.AddComponent<Image>();background.color=new Color(0,0,0,.7f);background.raycastTarget=true;
            materialInventoryRoot=overlay.gameObject;
            var panel=Box(overlay,"強化素材",Vector2.zero,new Vector2(1120,740),PanelColor,true);
            Label(panel,"強化素材（大マップごとの10種類）",new Vector2(24,20),new Vector2(870,44),25);
            MakeButton(panel,"CloseMaterials","戻る",new Vector2(960,20),new Vector2(136,44),CloseMaterialInventory);
            float[] x={24,318,540,650,932};float[] widths={280,208,96,264,164};
            string[] headings={"強化石","所属大マップ","所持数","強化用途","状態"};
            for(int column=0;column<5;column++)Label(panel,headings[column],new Vector2(x[column],88),new Vector2(widths[column],32),19);
            for(int row=0;row<10;row++)for(int column=0;column<5;column++)
                materialInventoryLabels[row,column]=Label(panel,"",new Vector2(x[column],132+row*48),new Vector2(widths[column],40),18);
            Label(panel,"同じ大マップ内のBossは同じ強化石を落とします。\n旧章の強化石も永久に保持されます。交換・上位素材での代用はできません。",new Vector2(24,640),new Vector2(1072,70),18);
        }
        private void RefreshMaterialInventory()
        {
            if(materialInventoryRoot==null || !materialInventoryRoot.activeSelf)return;
            for(int row=0;row<10;row++)
            {
                int tier=row+1;var definition=model.Economy.GetMaterialDefinition(tier);
                string id=definition?.bigMapId;
                bool configured=!string.IsNullOrWhiteSpace(id);
                bool unlocked=configured && upgradeProgressSource!=null && upgradeProgressSource.IsSharedBigMapUnlocked(id);
                materialInventoryLabels[row,0].text=unlocked?model.GetMaterialName(id):"？？？";
                materialInventoryLabels[row,1].text=configured?model.Economy.GetMaterialChapterName(id):$"第{tier}章（未設定）";
                materialInventoryLabels[row,2].text=unlocked?model.GetMaterialCount(id).ToString():"—";
                materialInventoryLabels[row,3].text=$"+{(tier-1)*5} ～ +{tier*5}";
                materialInventoryLabels[row,4].text=unlocked?"解放済み":"ロック中";
            }
        }

    }
}
