using System;
using System.Collections.Generic;
using UnityEngine;
namespace WordRpg.Combat
{
    public static class BossAttributeStore
    {
        [Serializable] public sealed class LockedBoss
        {
            public string stageId,bigMapId,configurationVersion;
            public WordJudge.LearningLanguage language;
            public double maxHP,attack,defense,peakATK,peakEffectiveHP;
            public int officialQuestionCount;
            public bool migratedLegacy;
            public int testBalanceMigrationVersion;
            public double adaptedBaseHP;
        }
        [Serializable] private sealed class Save { public int version=1; public List<LockedBoss> bosses=new List<LockedBoss>(); }
        private const string Key="WordBeatQuest.LockedBossAttributes.v1";
        private static bool Valid(LockedBoss value) => value!=null && value.maxHP>0 && value.attack>=0 && value.defense>=0 &&
            !double.IsNaN(value.maxHP) && !double.IsInfinity(value.maxHP) && !double.IsNaN(value.attack) && !double.IsInfinity(value.attack);
        private static double CalculateHP(WordJudge.MapDefinition stage,int count,double peakATK,CombatBalanceSettings c)
            => Math.Max(1,Math.Round(c.AdaptedBossBaseHP(stage,count)*Math.Pow(Math.Max(1,peakATK/Math.Max(1,c.StageValue(c.standardATK,stage.bigMapOrder,stage.stageOrder))),Math.Max(0,c.hpGrowthExponent)),MidpointRounding.AwayFromZero));
        private static LockedBoss Create(WordJudge.MapDefinition stage,WordJudge.LearningLanguage language,int count,PlayerPowerHistory.Peak peak,CombatBalanceSettings c)
            => new LockedBoss{stageId=stage.stageId,bigMapId=stage.bigMapId,language=language,
                configurationVersion=c.configurationVersion,officialQuestionCount=count,peakATK=peak.highestATK,peakEffectiveHP=peak.highestEffectiveHP,
                adaptedBaseHP=c.AdaptedBossBaseHP(stage,count),maxHP=CalculateHP(stage,count,peak.highestATK,c),
                attack=Math.Max(0,Math.Round(c.StageValue(c.bossATK,stage.bigMapOrder,stage.stageOrder)*Math.Pow(Math.Max(1,peak.highestEffectiveHP/Math.Max(1,c.StageValue(c.standardEffectiveHP,stage.bigMapOrder,stage.stageOrder))),Math.Max(0,c.attackGrowthExponent)),MidpointRounding.AwayFromZero)),
                defense=Math.Max(0,c.StageValue(c.bossDEF,stage.bigMapOrder,stage.stageOrder))};
        private static bool Write(Save save)
        {
            string json=JsonUtility.ToJson(save);PlayerPrefs.SetString(Key,json);PlayerPrefs.Save();
            return PlayerPrefs.GetString(Key)==json;
        }
        private static void BackupOnce(string key,string json)
        {
            if(PlayerPrefs.HasKey(key))return;
            PlayerPrefs.SetString(key,json);PlayerPrefs.Save();
            if(PlayerPrefs.GetString(key)!=json)throw new InvalidOperationException("Boss snapshot backup failed.");
        }
        public static bool TryGetOrLock(WordJudge.MapDefinition stage,WordJudge.LearningLanguage language,
            int questionCount,CombatStats stats,GachaSystem owner,CombatBalanceSettings c,bool legacyAttemptEvidence,out LockedBoss locked)
        {
            locked=null;
            if(stage==null || string.IsNullOrWhiteSpace(stage.stageId) || questionCount<=0)return false;
            try
            {
                string original=PlayerPrefs.HasKey(Key)?PlayerPrefs.GetString(Key):string.Empty;
                var save=original.Length>0?JsonUtility.FromJson<Save>(original):new Save();
                if(save?.bosses==null)return false;
                var peak=PlayerPowerHistory.Observe(stats,owner);
                locked=save.bosses.Find(b=>b!=null && b.stageId==stage.stageId && b.language==language);
                bool temporaryStage=language==WordJudge.LearningLanguage.English && c.legacyTestStageIds!=null && c.legacyTestStageIds.Contains(stage.stageId);
                if(locked!=null)
                {
                    // Only known temporary four-word legacy locks can upgrade. Valid adapted V1/V2 locks
                    // and every other permanent stage lock return unchanged, even after loadout growth.
                    bool upgrade=temporaryStage && questionCount<=4 && locked.officialQuestionCount==questionCount &&
                        locked.configurationVersion=="legacy-preserved" && locked.migratedLegacy && locked.testBalanceMigrationVersion<2;
                    if(!upgrade)return Valid(locked);
                    BackupOnce(Key+".BeforeTestBalanceV2."+stage.stageId+"."+(int)language,original);
                    double alreadyAdaptedHP=CalculateHP(stage,questionCount,locked.peakATK,c);
                    if(locked.maxHP==alreadyAdaptedHP)
                    {
                        // Previously adapted HP: adopt metadata only; do not reroll/recalculate any attributes.
                        locked.configurationVersion=c.configurationVersion;locked.testBalanceMigrationVersion=2;
                        locked.adaptedBaseHP=c.AdaptedBossBaseHP(stage,questionCount);locked.migratedLegacy=false;
                    }
                    else
                    {
                        int position=save.bosses.IndexOf(locked);
                        locked=Create(stage,language,questionCount,peak,c);locked.testBalanceMigrationVersion=2;
                        save.bosses[position]=locked;
                    }
                    return Valid(locked) && Write(save);
                }
                locked=Create(stage,language,questionCount,peak,c);
                if(temporaryStage && legacyAttemptEvidence && PlayerPrefs.HasKey("WordBeatQuest.BossGrowth.v1"))
                    BackupOnce(Key+".LegacySourceBeforeV2."+stage.stageId+"."+(int)language,PlayerPrefs.GetString("WordBeatQuest.BossGrowth.v1"));
                // Preserve old non-test attributes. Known test stages now use the adapted V2 calculation
                // instead of reintroducing the old 250-HP fallback at first lock.
                if(!temporaryStage && language==WordJudge.LearningLanguage.English && (BossProgression.GetStageState(stage.stageId,language)?.bossCleared==true || legacyAttemptEvidence))
                {
                    var old=BossProgression.Get(stage.stageId);
                    if(old!=null && old.maxHP>0 && old.attack>=0)
                    {locked.maxHP=old.maxHP;locked.attack=old.attack;locked.defense=0;locked.migratedLegacy=true;locked.configurationVersion="legacy-preserved";}
                    else if(stage.bossEnemy!=null && stage.bossEnemy.maxHP>0)
                    {locked.maxHP=stage.bossEnemy.maxHP;locked.attack=stage.bossEnemy.attackDamage;locked.defense=0;locked.migratedLegacy=true;locked.configurationVersion="legacy-preserved";}
                }
                if(!Valid(locked))return false;
                save.bosses.Add(locked);return Write(save);
            }
            catch(Exception exception){Debug.LogException(exception);locked=null;return false;}
        }
    }
}
