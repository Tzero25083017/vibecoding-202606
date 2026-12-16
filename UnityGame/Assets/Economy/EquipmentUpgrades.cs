using System;
using System.Collections.Generic;
using UnityEngine;
using WordRpg.Combat;

public partial class GachaSystem
{
    [Serializable] private sealed class MaterialBalance { public int tier; public string bigMapId,displayName; public long quantity; }
    [Serializable] private sealed class MaterialReceipt
    {
        public string challengeId,bigMapId;
        public int tier,quantity;
        public double probability;
    }
    public sealed class EnhancementQuote
    {
        public string instanceId,reason,materialBigMapId,materialName;
        public int level,targetLevel,cap,materialTier,materialCost;
        public long goldCost,materialOwned;
        public bool allowed;
        public int[] currentValues,nextValues;
    }
    private readonly HashSet<string> materialReceiptIds=new HashSet<string>(StringComparer.Ordinal);
    private int lastEquipmentOperationFrame=-1;
    private void InitializeEquipmentUpgradeSave()
    {
        if(data.materials==null)data.materials=new List<MaterialBalance>();
        if(data.materialReceipts==null)data.materialReceipts=new List<MaterialReceipt>();
        // Preserve old quantities, but make BigMapID the sole inventory key.
        var normalized=new List<MaterialBalance>();
        foreach(var balance in data.materials)
        {
            if(balance==null)continue;
            if(string.IsNullOrWhiteSpace(balance.bigMapId))
            {
                var legacy=Economy.GetMaterialDefinition(balance.tier);
                if(legacy!=null && !string.IsNullOrWhiteSpace(legacy.bigMapId))balance.bigMapId=legacy.bigMapId;
            }
            var definition=Economy.GetMaterialDefinition(balance.bigMapId);
            if(definition!=null)
            {balance.tier=definition.bigMapOrder;balance.displayName=Economy.GetMaterialDisplayName(balance.bigMapId);}
            var same=string.IsNullOrWhiteSpace(balance.bigMapId)?null:normalized.Find(m=>m.bigMapId==balance.bigMapId);
            if(same!=null)same.quantity=checked(same.quantity+balance.quantity);
            else normalized.Add(balance); // Unknown IDs remain saved, never redirected to another chapter.
        }
        data.materials=normalized;
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var item in data.inventory)
        {
            if(item==null)continue;
            if(string.IsNullOrWhiteSpace(item.instanceId) || !seen.Add(item.instanceId))
            {item.instanceId=Guid.NewGuid().ToString("N");seen.Add(item.instanceId);}
        }
    }
    private void RebuildMaterialReceiptIndex()
    {
        materialReceiptIds.Clear();
        foreach(var receipt in data.materialReceipts)if(receipt!=null && !string.IsNullOrEmpty(receipt.challengeId))materialReceiptIds.Add(receipt.challengeId);
    }
    private int FindEquipmentInstance(string id)
    {
        if(data==null || string.IsNullOrWhiteSpace(id))return -1;
        for(int i=0;i<data.inventory.Count;i++)if(data.inventory[i]!=null && data.inventory[i].instanceId==id)return i;
        return -1;
    }
    public long GetMaterialCount(int tier)
        => GetMaterialCount(Economy.GetMaterialDefinition(tier)?.bigMapId);
    public long GetMaterialCount(string bigMapId)
    {
        if(data==null || string.IsNullOrWhiteSpace(bigMapId))return 0;
        return data.materials.Find(m=>m!=null && m.bigMapId==bigMapId)?.quantity ?? 0;
    }
    public string GetMaterialName(string bigMapId) => Economy.GetMaterialDisplayName(bigMapId);
    // Legacy integration field retained for source compatibility; map progression no longer gates upgrades.
    public Func<int> EnhancementCapProvider; // Intentionally unused.
    public int GetCurrentEnhancementCap()
        => Math.Min(50,Math.Max(0,Economy.maxEnhancementLevel));
    public EnhancementQuote GetEnhancementQuote(string instanceId)
    {
        var quote=new EnhancementQuote{instanceId=instanceId,cap=GetCurrentEnhancementCap(),reason="装備を選択してください。"};
        int index=FindEquipmentInstance(instanceId);
        if(index<0)return quote;
        var item=data.inventory[index];quote.level=item.enhancementLevel;quote.targetLevel=quote.level+1;
        quote.currentValues=CombatStats.EquipmentBonuses(item);
        quote.nextValues=CombatStats.EquipmentBonuses(item,Math.Min(50,quote.targetLevel));
        if(quote.level<0 || !IsActiveSlot(item.slot)){quote.reason="この装備は強化できません。";return quote;}
        if(quote.level>=quote.cap){quote.reason=$"現在の強化上限：+{quote.cap}";return quote;}
        quote.materialTier=(quote.targetLevel-1)/5+1;
        if(quote.materialTier<1 || quote.materialTier>10){quote.reason="素材区分が無効です。";return quote;}
        var definition=Economy.GetMaterialDefinition(quote.materialTier);
        if(definition==null || string.IsNullOrWhiteSpace(definition.bigMapId))
        {quote.reason=$"第{quote.materialTier}章の強化石（BigMapID）が未設定です。";return quote;}
        quote.materialBigMapId=definition.bigMapId;quote.materialName=Economy.GetMaterialDisplayName(definition.bigMapId);
        quote.materialCost=Economy.GetEnhancementMaterialCost(quote.targetLevel);
        if(quote.materialCost<=0){quote.reason="素材消費設定を確認してください。";return quote;}
        quote.goldCost=Economy.GetEnhancementGoldCost(quote.targetLevel);
        quote.materialOwned=GetMaterialCount(quote.materialBigMapId);
        var shortages=new List<string>();
        if(quote.materialOwned<quote.materialCost)
            shortages.Add($"第{quote.materialTier}章：{quote.materialName}が{quote.materialCost-quote.materialOwned}個不足");
        if(!CanAfford(quote.goldCost))shortages.Add("ゴールド不足");
        if(shortages.Count>0){quote.reason=string.Join(" / ",shortages);return quote;}
        quote.allowed=true;quote.reason=string.Empty;return quote;
    }
    public bool TryEnhanceEquipment(string instanceId,int expectedLevel,out string reason)
    {
        var quote=GetEnhancementQuote(instanceId);reason=quote.reason;
        if(!quote.allowed)return false;
        int index=FindEquipmentInstance(instanceId);
        if(index<0 || quote.level!=expectedLevel || lastEquipmentOperationFrame==Time.frameCount)
        {reason="装備情報を更新してください。";return false;}
        string transaction="enhance:"+instanceId+":"+quote.targetLevel;
        if(goldTransactionIds.Contains(transaction)){reason="この強化は処理済みです。";return false;}
        var item=data.inventory[index];bool worn=IsEquipped(index);
        var material=data.materials.Find(m=>m!=null && m.bigMapId==quote.materialBigMapId);
        if(material==null || material.quantity<quote.materialCost){reason=$"第{quote.materialTier}章：{quote.materialName}が不足しています。";return false;}
        lastEquipmentOperationFrame=Time.frameCount;
        bool committed=CommitEconomy(()=>
        {
            data.coins-=quote.goldCost;material.quantity-=quote.materialCost;
            item.enhancementLevel=quote.targetLevel;
            MarkTransaction(transaction,"Enhancement",-(decimal)quote.goldCost);
        });
        if(committed && worn)
        {
            RefreshPermanentStats();
            EquipmentChanged?.Invoke(Equipped);SlotEquipmentChanged?.Invoke(item.slot,item);
        }
        reason=committed?$"強化成功：+{quote.targetLevel}":"保存できませんでした。";return committed;
    }
    public bool SetEquipmentLocked(string instanceId,bool locked)
    {
        int index=FindEquipmentInstance(instanceId);if(index<0)return false;
        return CommitEconomy(()=>data.inventory[index].isLocked=locked);
    }
    public string GetDismantleBlockReason(string instanceId)
    {
        int index=FindEquipmentInstance(instanceId);
        if(index<0)return "装備を選択してください。";
        if(IsEquipped(index))return "装備中は分解できません。";
        if(data.inventory[index].isLocked)return "ロック中は分解できません。";
        return string.Empty;
    }
    public bool TryDismantleEquipment(string instanceId,bool confirmedSSR,out string reason)
    {
        reason=GetDismantleBlockReason(instanceId);if(reason.Length>0)return false;
        int index=FindEquipmentInstance(instanceId);var item=data.inventory[index];
        if(item.rarity==Rarity.SSR && !confirmedSSR){reason="SSR装備の分解を確認してください。";return false;}
        string transaction="dismantle:"+instanceId;
        if(goldTransactionIds.Contains(transaction) || lastEquipmentOperationFrame==Time.frameCount)
        {reason="処理済み、または処理中です。";return false;}
        long price=Economy.GetDismantlePrice(item.rarity);
        lastEquipmentOperationFrame=Time.frameCount;
        bool committed=CommitEconomy(()=>
        {
            // A vacant slot deletes this instance without shifting other saved inventory indices.
            data.inventory[index]=null;
            Credit(price);MarkTransaction(transaction,"Dismantle",price);
        });
        reason=committed?$"分解しました。ゴールド +{price}":"保存できませんでした。";return committed;
    }
    public int GetClaimedBossMaterial(string challengeId)
    {
        if(data==null || string.IsNullOrWhiteSpace(challengeId))return -1;
        return data.materialReceipts.Find(r=>r!=null && r.challengeId==challengeId)?.quantity ?? -1;
    }
    public bool TryClaimBossMaterial(BossBattleResult supplied)
    {
        if(data==null || supplied==null || string.IsNullOrWhiteSpace(supplied.challengeId))return false;
        if(materialReceiptIds.Contains(supplied.challengeId)){CompleteMaterialOutbox(supplied.challengeId);return true;}
        string key="WordBeatQuest.BossResult.v1."+supplied.challengeId;
        if(!PlayerPrefs.HasKey(key))return false;
        var result=JsonUtility.FromJson<BossBattleResult>(PlayerPrefs.GetString(key));
        // Old probability-only settlements default to version 0 and are deliberately ineligible.
        if(result==null || result.challengeId!=supplied.challengeId || result.materialRewardVersion!=1 || !result.victory ||
            !result.materialRollCompleted || result.materialTier<1 || result.materialTier>10 ||
            string.IsNullOrWhiteSpace(result.bigMapId) || result.materialDroppedCount<0 || result.materialDroppedCount>1)return false;
        var definition=Economy.GetMaterialDefinition(result.bigMapId);
        if(definition==null || definition.bigMapOrder!=result.materialTier)return false;
        bool committed=CommitEconomy(()=>
        {
            var material=data.materials.Find(m=>m!=null && m.bigMapId==result.bigMapId);
            if(material==null){material=new MaterialBalance{tier=result.materialTier,bigMapId=result.bigMapId,displayName=Economy.GetMaterialDisplayName(result.bigMapId)};data.materials.Add(material);}
            material.quantity=checked(material.quantity+result.materialDroppedCount);
            data.materialReceipts.Add(new MaterialReceipt{challengeId=result.challengeId,bigMapId=result.bigMapId,
                tier=result.materialTier,quantity=result.materialDroppedCount,probability=result.materialDropValue});
        });
        if(committed)CompleteMaterialOutbox(result.challengeId);
        return committed;
    }
    [Serializable] private sealed class MaterialOutbox { public List<string> ids=new List<string>(); }
    private const string MaterialOutboxKey="WordBeatQuest.BossMaterialPending.v1";
    private static MaterialOutbox ReadMaterialOutbox()
    {
        var box=PlayerPrefs.HasKey(MaterialOutboxKey)?JsonUtility.FromJson<MaterialOutbox>(PlayerPrefs.GetString(MaterialOutboxKey)):new MaterialOutbox();
        if(box?.ids==null)throw new InvalidOperationException("Material delivery journal cannot be read; original retained.");
        return box;
    }
    public static void SaveBossMaterialSettlement(BossBattleResult result,string resultKey)
    {
        var box=ReadMaterialOutbox();
        if(!box.ids.Contains(result.challengeId))box.ids.Add(result.challengeId);
        PlayerPrefs.SetString(resultKey,JsonUtility.ToJson(result));
        PlayerPrefs.SetString(MaterialOutboxKey,JsonUtility.ToJson(box));PlayerPrefs.Save();
    }
    private static void CompleteMaterialOutbox(string challengeId)
    {
        try
        {
            var box=ReadMaterialOutbox();
            if(!box.ids.Remove(challengeId))return;
            PlayerPrefs.SetString(MaterialOutboxKey,JsonUtility.ToJson(box));PlayerPrefs.Save();
        }
        catch(Exception exception){Debug.LogException(exception);} // Receipt still prevents a second grant.
    }
    private void RecoverPendingBossMaterials()
    {
        try
        {
            foreach(string id in new List<string>(ReadMaterialOutbox().ids))
            {
                string key="WordBeatQuest.BossResult.v1."+id;
                if(PlayerPrefs.HasKey(key))TryClaimBossMaterial(JsonUtility.FromJson<BossBattleResult>(PlayerPrefs.GetString(key)));
            }
        }
        catch(Exception exception){Debug.LogException(exception);}
    }

}
