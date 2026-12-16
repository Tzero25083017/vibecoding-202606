using System;
using System.Collections.Generic;
using UnityEngine;
using WordRpg.Combat;

/// <summary>Additive progression save; never rewrites the inventory or existing map-unlock key.</summary>
public static class BossProgression
{
    [Serializable]
    public class Settings
    {
        [HideInInspector] public int minimumLearnedWords = 3; // Legacy serialized value, not the eligibility rule.
        [Range(0,1)] public float bossUnlockLearningRatio = .8f;
        [HideInInspector] public int minimumReviewWords = 20; // Legacy; V1 uses CombatBalance.officialReviewWords.
        public bool restorePlayerHPOnChallenge = true;
        [Min(0)] public float failureReturnDelay = 2f;
        // Legacy growth coefficients remain serialized for compatibility, no longer used.
        [HideInInspector] public float targetSpellHits = 6f;
        [HideInInspector] public float playerHPWeight = .5f;
        [HideInInspector] public float hpGrowth = 1.15f;
        [HideInInspector] public float playerHPDamageFraction = .18f;
        [HideInInspector] public float attackGrowth = 1.15f;
        [HideInInspector] public int minimumBossHP = 250;
        [HideInInspector] public int maximumBossHP = 100000;
        [HideInInspector] public int minimumBossATK = 20;
        [HideInInspector] public int maximumBossATK = 10000;
    }
    [Serializable]
    public class Snapshot
    {
        public int sourceMap, nextMap, atk, def, maxHP, spd;
        public string sourceStageId, nextStageId;
        public List<GachaSystem.Equipment> equipment = new List<GachaSystem.Equipment>();
    }
    [Serializable]
    public class GeneratedBoss
    {
        public int mapIndex, maxHP, attack;
        public string stageId;
        public Snapshot source;
    }
    [Serializable]
    public class StageState
    {
        public string stageId, bigMapId;
        public WordJudge.LearningLanguage language;
        public bool unlocked, normalComplete, bossEligible, bossCleared, firstClearDispatched;
    }
    [Serializable]
    public class BigMapState
    {
        public string bigMapId;
        public WordJudge.LearningLanguage language;
        public bool complete;
    }
    public static event Action<string,WordJudge.LearningLanguage> FirstStageCleared;
    [Serializable]
    private class Save
    {
        public bool stableStageMigration;
        public List<StageState> stages = new List<StageState>();
        public List<BigMapState> bigMaps = new List<BigMapState>();
        public List<int> completedNormalMaps = new List<int>();
        public List<int> bossUnlockedMaps = new List<int>();
        public bool separateEntryMigration;
        public List<int> defeatedMaps = new List<int>();
        public List<GeneratedBoss> bosses = new List<GeneratedBoss>();
        public List<Snapshot> victories = new List<Snapshot>();
    }
    private const string Key = "WordBeatQuest.BossGrowth.v1";
    private static Save Read()
    {
        Save save = null;
        if(PlayerPrefs.HasKey(Key))
        {
            try { save=JsonUtility.FromJson<Save>(PlayerPrefs.GetString(Key)); }
            catch(ArgumentException)
            {
                // Do not overwrite a damaged progression save or regenerate a different Boss.
                Debug.LogWarning("ボス成長データを読み込めません。既存データは変更しません。");
                return null;
            }
            if(save==null)return null;
        }
        if(save==null)save=new Save();
        if(save.stages==null)save.stages=new List<StageState>();
        if(save.bigMaps==null)save.bigMaps=new List<BigMapState>();
        if(save.completedNormalMaps==null)save.completedNormalMaps=new List<int>();
        if(save.bossUnlockedMaps==null)save.bossUnlockedMaps=new List<int>();
        if(save.defeatedMaps==null)save.defeatedMaps=new List<int>();
        if(save.bosses==null)save.bosses=new List<GeneratedBoss>();
        if(save.victories==null)save.victories=new List<Snapshot>();
        return save;
    }
    private static void Write(Save save)
    {
        PlayerPrefs.SetString(Key,JsonUtility.ToJson(save));
        PlayerPrefs.Save();
    }
    public static void MigrateEntryStates(int previouslyUnlockedMap)
    {
        var save=Read();
        if(save==null || save.separateEntryMigration)return;
        // The old sequential unlock key proves earlier Bosses were defeated. Do not regenerate them.
        for(int map=0;map<previouslyUnlockedMap;map++)
            if(!save.defeatedMaps.Contains(map))save.defeatedMaps.Add(map);
        foreach(int map in save.defeatedMaps)
        {
            if(!save.completedNormalMaps.Contains(map))save.completedNormalMaps.Add(map);
            if(!save.bossUnlockedMaps.Contains(map))save.bossUnlockedMaps.Add(map);
        }
        save.separateEntryMigration=true;
        Write(save);
    }
    public static bool IsNormalComplete(int map) => Read()?.completedNormalMaps.Contains(map) == true;
    public static bool IsBossUnlocked(int map) => Read()?.bossUnlockedMaps.Contains(map) == true;
    public static bool IsBossComplete(int map) => Read()?.defeatedMaps.Contains(map) == true;
    public static bool CompleteNormalLearning(int map)
    {
        var save=Read();
        if(save==null)return false;
        bool changed=false;
        if(!save.completedNormalMaps.Contains(map)){save.completedNormalMaps.Add(map);changed=true;}
        if(!save.bossUnlockedMaps.Contains(map)){save.bossUnlockedMaps.Add(map);changed=true;}
        if(changed)Write(save);
        return true;
    }
    private static StageState Stage(Save save,string id,WordJudge.LearningLanguage language,bool create=false)
    {
        if(string.IsNullOrWhiteSpace(id))return null;
        var state=save.stages.Find(s=>s!=null && s.stageId==id && s.language==language);
        if(state==null && create){state=new StageState {stageId=id,language=language};save.stages.Add(state);}
        return state;
    }
    public static StageState GetStageState(string id,WordJudge.LearningLanguage language)
    {var save=Read();return save!=null?Stage(save,id,language):null;}
    public static void BindStages(IList<WordJudge.MapDefinition> maps,int legacyUnlocked)
    {
        var save=Read();if(save==null || maps==null)return;
        bool migrate=!save.stableStageMigration,changed=false;
        for(int i=0;i<maps.Count;i++)
        {
            var map=maps[i];if(map==null || string.IsNullOrWhiteSpace(map.stageId))continue;
            var state=Stage(save,map.stageId,WordJudge.LearningLanguage.English);
            if(state==null){state=Stage(save,map.stageId,WordJudge.LearningLanguage.English,true);changed=true;}
            if(state.bigMapId!=map.bigMapId){state.bigMapId=map.bigMapId;changed=true;}
            if(migrate)
            {
                state.unlocked=i<=legacyUnlocked || save.defeatedMaps.Contains(i);
                state.normalComplete=save.completedNormalMaps.Contains(i);
                state.bossCleared=save.defeatedMaps.Contains(i);
                // Previously cleared Bosses stay replayable; older 3-word eligibility is re-evaluated at 80%.
                state.bossEligible=state.bossCleared;
                state.firstClearDispatched=state.bossCleared;
            }
        }
        if(migrate)
        {
            foreach(var boss in save.bosses)
                if(boss!=null && string.IsNullOrWhiteSpace(boss.stageId) && boss.mapIndex>=0 && boss.mapIndex<maps.Count)boss.stageId=maps[boss.mapIndex]?.stageId;
            foreach(var snapshot in save.victories)
                if(snapshot!=null)
                {
                    if(snapshot.sourceMap>=0 && snapshot.sourceMap<maps.Count)snapshot.sourceStageId=maps[snapshot.sourceMap]?.stageId;
                    if(snapshot.nextMap>=0 && snapshot.nextMap<maps.Count)snapshot.nextStageId=maps[snapshot.nextMap]?.stageId;
                }
            save.stableStageMigration=true;changed=true;
        }
        if(UpdateBigMaps(save,maps,WordJudge.LearningLanguage.English))changed=true;
        if(changed)Write(save);
    }
    private static bool UpdateBigMaps(Save save,IList<WordJudge.MapDefinition> maps,WordJudge.LearningLanguage language)
    {
        bool changed=false;var ids=new HashSet<string>();
        foreach(var map in maps)if(map!=null && !string.IsNullOrWhiteSpace(map.bigMapId))ids.Add(map.bigMapId);
        foreach(string id in ids)
        {
            bool complete=true;
            foreach(var map in maps)
                if(map!=null && map.bigMapId==id && Stage(save,map.stageId,language)?.bossCleared!=true){complete=false;break;}
            var group=save.bigMaps.Find(g=>g!=null && g.bigMapId==id && g.language==language);
            if(group==null){group=new BigMapState {bigMapId=id,language=language};save.bigMaps.Add(group);changed=true;}
            if(group.complete!=complete){group.complete=complete;changed=true;}
        }
        return changed;
    }
    public static bool CompleteStageLearning(string id,WordJudge.LearningLanguage language)
    {
        var save=Read();if(save==null)return false;
        var state=Stage(save,id,language);if(state==null || !state.unlocked)return false;
        if(!state.normalComplete || !state.bossEligible){state.normalComplete=state.bossEligible=true;Write(save);}
        return true;
    }
    public static int GetCompletedBigMapCount(WordJudge.LearningLanguage language)
    {
        var save=Read();if(save==null)return 0;
        return save.bigMaps.FindAll(g=>g!=null && g.language==language && g.complete).Count;
    }
    public static GeneratedBoss Get(string stageId)
    {var save=Read();return save?.bosses.Find(b=>b!=null && b.stageId==stageId);}

    public static GeneratedBoss Get(int map)
    {
        var save=Read();
        return save?.bosses.Find(b=>b!=null && b.mapIndex==map);
    }
    public static bool RecordVictory(int map,int nextMap,bool nextAlreadyUnlocked,GachaSystem equipment,CombatStats stats,Settings settings,string stageId=null,string nextStageId=null,IList<WordJudge.MapDefinition> stages=null,IEnumerable<GachaSystem.Equipment> capturedLoadout=null)
    {
        var save=Read();
        if(save==null)return false;
        var stable=Stage(save,stageId,WordJudge.LearningLanguage.English);
        if(!string.IsNullOrWhiteSpace(stageId) ? stable?.bossCleared==true : save.defeatedMaps.Contains(map))return true;
        if(!string.IsNullOrWhiteSpace(stageId) && stable==null)return false;
        var snapshot=new Snapshot { sourceMap=map,nextMap=nextMap,sourceStageId=stageId,nextStageId=nextStageId,atk=stats.ATK,def=stats.DEF,maxHP=stats.MaxHP,spd=stats.SPD };
        if(capturedLoadout!=null)
        {
            foreach(var item in capturedLoadout)if(item!=null)
                snapshot.equipment.Add(JsonUtility.FromJson<GachaSystem.Equipment>(JsonUtility.ToJson(item)));
        }
        else if(equipment!=null)
            foreach(GachaSystem.EquipmentSlot slot in Enum.GetValues(typeof(GachaSystem.EquipmentSlot)))
            {
                if(!GachaSystem.IsActiveSlot(slot))continue;
                var item=equipment.GetEquipped(slot);
                if(item!=null)snapshot.equipment.Add(JsonUtility.FromJson<GachaSystem.Equipment>(JsonUtility.ToJson(item)));
            }
        // Boss attributes are now locked on first actual challenge, never on unlock.
        if(!save.completedNormalMaps.Contains(map))save.completedNormalMaps.Add(map);
        if(!save.bossUnlockedMaps.Contains(map))save.bossUnlockedMaps.Add(map);
        save.victories.Add(snapshot);
        if(!save.defeatedMaps.Contains(map))save.defeatedMaps.Add(map);
        bool dispatch=false;
        if(stable!=null)
        {
            stable.bossCleared=stable.normalComplete=stable.bossEligible=true;
            dispatch=!stable.firstClearDispatched;stable.firstClearDispatched=true;
            if(!string.IsNullOrWhiteSpace(nextStageId))
            {
                var next=Stage(save,nextStageId,WordJudge.LearningLanguage.English);
                if(next!=null)next.unlocked=true;
            }
            if(stages!=null)UpdateBigMaps(save,stages,WordJudge.LearningLanguage.English);
        }
        PlayerPrefs.SetString(Key,JsonUtility.ToJson(save));
        PlayerPrefs.Save();
        if(dispatch && FirstStageCleared!=null)
            foreach(Action<string,WordJudge.LearningLanguage> callback in FirstStageCleared.GetInvocationList())
                try{callback(stageId,WordJudge.LearningLanguage.English);}catch(Exception exception){Debug.LogException(exception);}
        return true;
    }
}
