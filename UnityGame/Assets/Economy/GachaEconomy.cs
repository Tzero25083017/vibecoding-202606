using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using WordRpg.Economy;

// Extends the existing inventory save and wallet; no second currency store or manager.
public partial class GachaSystem
{
    [Header("Economy (Resources/Economy/EconomyBalance)")]
    public EconomyBalanceSettings economyBalance;
    public EconomyBalanceSettings Economy => economyBalance!=null?economyBalance:EconomyBalanceSettings.Current;
    public int PullCost => Math.Max(0,Economy.gachaPrice);
    [Serializable] private class GoldTransaction { public string id,source,amount; }
    private readonly HashSet<string> goldTransactionIds=new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> economicWordIds=new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> economicBossIds=new HashSet<string>(StringComparer.Ordinal);
    private bool committingEconomy;
    public event Action<long> GoldChanged;
    public long GetGold() => data!=null?data.coins:0;
    public bool CanAfford(long amount) => data!=null && amount>=0 && data.coins>=amount;
    private void InitializeEconomySave()
    {
        if(data.goldTransactions==null)data.goldTransactions=new List<GoldTransaction>();
        if(data.economicWordIds==null)data.economicWordIds=new List<string>();
        if(data.economicBossIds==null)data.economicBossIds=new List<string>();
        if(string.IsNullOrEmpty(data.goldRemainder))data.goldRemainder="0";
        InitializeEquipmentUpgradeSave();
        RebuildEconomicIndices();
    }
    private void RebuildEconomicIndices()
    {
        goldTransactionIds.Clear();economicWordIds.Clear();economicBossIds.Clear();
        RebuildMaterialReceiptIndex();
        foreach(var transaction in data.goldTransactions)if(transaction!=null && !string.IsNullOrEmpty(transaction.id))goldTransactionIds.Add(transaction.id);
        foreach(string id in data.economicWordIds)if(!string.IsNullOrEmpty(id))economicWordIds.Add(id);
        foreach(string id in data.economicBossIds)if(!string.IsNullOrEmpty(id))economicBossIds.Add(id);
    }
    private bool CommitEconomy(Action change)
    {
        if(data==null || committingEconomy)return false;
        string before=JsonUtility.ToJson(data);
        committingEconomy=true;
        try { change();Save();RebuildEconomicIndices(); }
        catch(Exception exception)
        {
            data=JsonUtility.FromJson<SaveData>(before);RebuildEconomicIndices();
            // Keep wallet, inventory and transaction marker as one consistent document even on failure.
            PlayerPrefs.SetString(SaveKey,before);Debug.LogException(exception);return false;
        }
        finally{committingEconomy=false;}
        // UI callbacks cannot turn a successfully committed transaction into a reported failure.
        try{RefreshUI();}catch(Exception exception){Debug.LogException(exception);}
        if(GoldChanged!=null)foreach(Action<long> callback in GoldChanged.GetInvocationList())
            try{callback(data.coins);}catch(Exception exception){Debug.LogException(exception);}
        return true;
    }
    private void Credit(decimal amount)
    {
        decimal remainder=decimal.Parse(data.goldRemainder,CultureInfo.InvariantCulture);
        if(remainder<0 || remainder>=1 || amount<0 || data.coins<0)throw new InvalidOperationException("Invalid gold balance; original retained.");
        decimal sum=remainder+amount, whole=decimal.Floor(sum);
        data.coins=checked(data.coins+(long)whole);
        data.goldRemainder=(sum-whole).ToString(CultureInfo.InvariantCulture);
    }
    private void MarkTransaction(string id,string source,decimal amount)
        => data.goldTransactions.Add(new GoldTransaction{id=id,source=source,amount=amount.ToString(CultureInfo.InvariantCulture)});
    public bool AddGold(double amount,string source,string transactionId)
    {
        if(data==null || double.IsNaN(amount) || double.IsInfinity(amount) || amount<0 ||
            string.IsNullOrWhiteSpace(transactionId) || goldTransactionIds.Contains(transactionId))return false;
        try
        {
            decimal precise=decimal.Parse(amount.ToString("R",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture);
            return CommitEconomy(()=>{Credit(precise);MarkTransaction(transactionId,source,precise);});
        }
        catch(OverflowException){return false;}
    }
    public bool TrySpendGold(long amount,string source,string transactionId) => TrySpendGoldAndGrant(amount,source,transactionId,null);
    private bool TrySpendGoldAndGrant(long amount,string source,string transactionId,Equipment grant)
    {
        if(!CanAfford(amount) || string.IsNullOrWhiteSpace(transactionId) || goldTransactionIds.Contains(transactionId))return false;
        return CommitEconomy(()=>
        {
            data.coins-=amount;
            if(grant!=null)data.inventory.Add(grant);
            MarkTransaction(transactionId,source,-(decimal)amount);
        });
    }
    // One-time compatibility baseline; these are economic eligibility IDs, not learning records.
    public void InitializeEconomicHistory(IEnumerable<string> previouslyStudiedWords,IEnumerable<string> previouslyClearedStages)
    {
        if(data==null || data.economicHistoryInitialized)return;
        CommitEconomy(()=>
        {
            foreach(string id in previouslyStudiedWords)if(!string.IsNullOrEmpty(id) && !data.economicWordIds.Contains(id))data.economicWordIds.Add(id);
            foreach(string id in previouslyClearedStages)if(!string.IsNullOrEmpty(id) && !data.economicBossIds.Contains(id))data.economicBossIds.Add(id);
            data.economicHistoryInitialized=true;
        });
    }
    public bool RecordFirstWordEconomy(string wordId)
    {
        if(data==null || !data.economicHistoryInitialized || string.IsNullOrWhiteSpace(wordId) || economicWordIds.Contains(wordId))return false;
        bool reward=Economy.enableFirstWordReward;
        return CommitEconomy(()=>
        {
            data.economicWordIds.Add(wordId);
            decimal amount=reward?(decimal)Math.Max(0,Economy.firstWordRewardGold):0;
            Credit(amount);MarkTransaction("first-word:"+wordId,"FirstWord",amount);
        }) && reward;
    }
    public int ObserveEconomicProgress(int highestUnlocked)
    {
        if(data==null)return Math.Max(0,highestUnlocked);
        if(highestUnlocked>data.highestEconomicProgress)CommitEconomy(()=>data.highestEconomicProgress=highestUnlocked);
        return Math.Max(data.highestEconomicProgress,highestUnlocked);
    }
    public bool RewardBossGold(WordRpg.Combat.BossBattleResult result,WordJudge.MapDefinition stage,
        bool finalBoss,double mapMultiplier,double decay)
    {
        if(data==null || result==null || !result.victory || stage==null || string.IsNullOrWhiteSpace(result.challengeId))return false;
        string transaction="boss-clear:"+result.challengeId;
        if(goldTransactionIds.Contains(transaction))return false;
        bool first=result.firstClear && !economicBossIds.Contains(stage.stageId);
        double basis=Economy.BossBaseGold(stage,finalBoss)*Math.Max(0,Economy.bossGoldMultiplier)*decay;
        if(Economy.applyMapMultiplierToBoss)basis*=mapMultiplier;
        if(Economy.applyBossAccuracyModifier)basis*=Math.Max(0,Math.Min(1,result.initialAccuracy));
        double extra=first && Economy.enableBossFirstClearExtra ? Math.Max(0,finalBoss?Economy.finalBossFirstClearGold:Economy.ordinaryBossFirstClearGold):0;
        return CommitEconomy(()=>
        {
            decimal amount=(decimal)(basis+extra);Credit(amount);MarkTransaction(transaction,"BossClear",amount);
            if(!economicBossIds.Contains(stage.stageId))data.economicBossIds.Add(stage.stageId);
        });
    }
}
