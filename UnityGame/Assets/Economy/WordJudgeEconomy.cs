using System;
using System.Collections.Generic;
using WordRpg.Economy;

public partial class WordJudge
{
    private string normalEconomicSessionId;
    private bool normalEnemyGoldSettled;
    private double battleMapGoldMultiplier=1, battleProgressGoldMultiplier=1;
    public int RefreshSharedEconomicProgress(){EnsureMapProgressLoaded();return SharedUnlockedEconomicProgress();}
    public bool IsSharedBigMapUnlocked(string bigMapId)
    {
        if(string.IsNullOrWhiteSpace(bigMapId))return false;
        EnsureMapProgressLoaded();
        foreach(var stage in maps)
        {
            if(stage==null || stage.bigMapId!=bigMapId)continue;
            foreach(LearningLanguage language in Enum.GetValues(typeof(LearningLanguage)))
                if(BossProgression.GetStageState(stage.stageId,language)?.unlocked==true)return true;
        }
        return false;
    }
    private int SharedUnlockedEconomicProgress()
    {
        int highest=0;
        foreach(var stage in maps)
        {
            if(stage==null || string.IsNullOrWhiteSpace(stage.stageId))continue;
            foreach(LearningLanguage language in Enum.GetValues(typeof(LearningLanguage)))
                if(BossProgression.GetStageState(stage.stageId,language)?.unlocked==true)
                    highest=Math.Max(highest,EconomyBalanceSettings.StageProgress(stage));
        }
        return gachaSystem!=null?gachaSystem.ObserveEconomicProgress(highest):highest;
    }
    private void BeginEconomicSession()
    {
        normalEconomicSessionId=Guid.NewGuid().ToString("N");normalEnemyGoldSettled=false;
        if(gachaSystem==null)return;
        EnsureProgressIndex();
        var studied=new HashSet<string>(StringComparer.Ordinal);
        foreach(var record in learningHistory.records)
        {
            if(record==null || string.IsNullOrWhiteSpace(record.wordId))continue;
            // Conservative old-save baseline: never turn existing study history into a new grant.
            if(record.learningCount>0 || record.learningCorrectCount>0 || record.correctCount>0 ||
                record.bossReviewCount>0 || record.bossReviewTimeoutCount>0 || record.firstLearningAchieved || record.firstLearnedAtUtc>0)
                studied.Add(record.wordId);
        }
        var cleared=new HashSet<string>(StringComparer.Ordinal);
        foreach(var stage in maps)if(stage!=null)
            foreach(LearningLanguage language in Enum.GetValues(typeof(LearningLanguage)))
                if(BossProgression.GetStageState(stage.stageId,language)?.bossCleared==true)cleared.Add(stage.stageId);
        gachaSystem.InitializeEconomicHistory(studied,cleared);
        battleMapGoldMultiplier=gachaSystem.Economy.MapMultiplier(CurrentMap);
        // Capture before victory unlocks the next stage, so that unlock does not tax its own clear.
        battleProgressGoldMultiplier=gachaSystem.Economy.Decay(SharedUnlockedEconomicProgress(),EconomyBalanceSettings.StageProgress(CurrentMap));
    }
    private void RewardNormalEnemyGold()
    {
        if(bossEncounterActive || normalEnemyGoldSettled || enemyHp>0 || gachaSystem==null)return;
        string transaction="normal-kill:"+normalEconomicSessionId+":"+enemyGeneration;
        double amount=gachaSystem.Economy.NormalKillGold(normalEnemyWords.Count,battleMapGoldMultiplier,battleProgressGoldMultiplier);
        normalEnemyGoldSettled=gachaSystem.AddGold(amount,"NormalKill",transaction);
    }
    private void RewardLearningCompletionGold()
    {
        if(gachaSystem==null || string.IsNullOrEmpty(normalEconomicSessionId))return;
        double amount=gachaSystem.Economy.enableLearningCompletionReward?
            Math.Max(0,gachaSystem.Economy.learningCompletionRewardGold)*battleMapGoldMultiplier*battleProgressGoldMultiplier:0;
        gachaSystem.AddGold(amount,"LearningCompletion","learning-complete:"+normalEconomicSessionId);
    }
    private void RewardBossEconomy()
    {
        if(gachaSystem==null || LastBossResult==null || !LastBossResult.victory)return;
        gachaSystem.RewardBossGold(LastBossResult,CurrentMap,Balance.IsFinalBoss(CurrentMap),battleMapGoldMultiplier,battleProgressGoldMultiplier);
        gachaSystem.TryClaimBossMaterial(LastBossResult);
        SharedUnlockedEconomicProgress(); // Persist the newly unlocked shared high-water mark.
    }
}
