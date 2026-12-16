using System;
using System.Collections.Generic;
using UnityEngine;

namespace WordRpg.Economy
{
    [CreateAssetMenu(menuName="Word RPG/Economy Balance")]
    public sealed class EconomyBalanceSettings : ScriptableObject
    {
        [Header("普通戦闘ゴールド")]
        [Min(0)] public double baseKillGold=1, goldPerWord=3;
        [Min(0)] public int maxRewardWordCount=5;
        [Header("マップ経済成長（時給は参考値のみ・自動付与なし）")]
        public List<MapIncome> maps=new List<MapIncome>();
        [Serializable] public class MapIncome
        {
            public string bigMapId;
            public string materialName,chapterName;
            [Range(1,10)] public int bigMapOrder=1;
            public double idealTotalHourlyIncome=1500, targetBattleIncome=1319;
            [Tooltip("Enabled: Target Battle Income / map 1 target. Disable to use Manual Multiplier.")]
            public bool useTargetIncomeRatio=true;
            [Tooltip("Actual multiplier override when Use Target Income Ratio is disabled.")]
            [Min(0)] public double manualMultiplier=1;
        }
        [Header("旧ステージ報酬減衰")]
        [Range(0,1)] public double decayPerStage=.05, minimumRewardMultiplier=.10;
        [Header("初回学習報酬（WordID共有）")]
        public bool enableFirstWordReward=false;
        [Min(0)] public double firstWordRewardGold=5;
        [Header("学習完了報酬")]
        public bool enableLearningCompletionReward=false;
        [Min(0)] public double learningCompletionRewardGold=20;
        [Header("Bossゴールド（素材・OVERKILLとは独立）")]
        [Min(0)] public double ordinaryBossBaseGold=60, finalBossBaseGold=60;
        [Min(0)] public double ordinaryBossFirstClearGold=0, finalBossFirstClearGold=0;
        public bool enableBossFirstClearExtra=false, applyBossAccuracyModifier=false, applyMapMultiplierToBoss=false;
        [Min(0)] public double bossGoldMultiplier=1;
        public List<BossGoldOverride> bossOverrides=new List<BossGoldOverride>();
        [Serializable] public class BossGoldOverride { public string stageId; [Min(0)] public double baseGold; }
        [Header("GACHA価格")]
        [Min(0)] public int gachaPrice=100;
        [Header("装備分解価格（接口のみ）")]
        [Min(0)] public int dismantleR=10, dismantleSR=30, dismantleSSR=100, dismantleN=0;
        [Header("装備強化費用（接口のみ）")]
        [Min(0)] public int baseEnhancementCost=10, enhancementCostPerLevel=2;
        [Min(1)] public int maxEnhancementLevel=50;
        public int[] enhancementMaterialCosts = {2,2,3,4,5};
        public int GetEnhancementMaterialCost(int targetLevel)
        {
            if(targetLevel<1 || targetLevel>Math.Min(50,maxEnhancementLevel) || enhancementMaterialCosts==null || enhancementMaterialCosts.Length!=5)return 0;
            return Math.Max(0,enhancementMaterialCosts[(targetLevel-1)%5]);
        }

        public MapIncome GetMaterialDefinition(int chapter)
        {
            var definition=chapter>=1 && chapter<=10?maps.Find(m=>m!=null && m.bigMapOrder==chapter):null;
            if(definition!=null && !string.IsNullOrWhiteSpace(definition.bigMapId) &&
                maps.FindAll(m=>m!=null && m.bigMapId==definition.bigMapId).Count!=1)return null;
            return definition;
        }
        public MapIncome GetMaterialDefinition(string bigMapId)
        {
            if(string.IsNullOrWhiteSpace(bigMapId))return null;
            var matches=maps.FindAll(m=>m!=null && m.bigMapId==bigMapId);
            return matches.Count==1?matches[0]:null;
        }
        public string GetMaterialDisplayName(string bigMapId)
        {
            var definition=GetMaterialDefinition(bigMapId);
            return definition==null?"未設定の強化石":string.IsNullOrWhiteSpace(definition.materialName)?$"第{definition.bigMapOrder}章の強化石":definition.materialName;
        }
        public string GetMaterialChapterName(string bigMapId)
        {
            var definition=GetMaterialDefinition(bigMapId);
            return definition==null?"未設定":string.IsNullOrWhiteSpace(definition.chapterName)?$"第{definition.bigMapOrder}章":definition.chapterName;
        }
        public double MapMultiplier(WordJudge.MapDefinition stage)
        {
            if(stage==null)return 1;
            var entry=maps.Find(m=>m!=null && !string.IsNullOrEmpty(m.bigMapId) && m.bigMapId==stage.bigMapId)
                ?? maps.Find(m=>m!=null && m.bigMapOrder==stage.bigMapOrder);
            if(entry==null)return 1;
            var first=maps.Find(m=>m!=null && m.bigMapOrder==1);
            return Math.Max(0,entry.useTargetIncomeRatio ? entry.targetBattleIncome/Math.Max(1,first?.targetBattleIncome ?? 1319) : entry.manualMultiplier);
        }
        public static int StageProgress(WordJudge.MapDefinition stage)
            => stage==null?0:(Mathf.Clamp(stage.bigMapOrder,1,10)-1)*10+Mathf.Clamp(stage.stageOrder,1,10);
        public double Decay(int highest,int current)
            => Math.Max(Math.Max(0,Math.Min(1,minimumRewardMultiplier)),Math.Pow(1-Math.Max(0,Math.Min(1,decayPerStage)),Math.Max(0,highest-current)));
        public double NormalKillGold(int distinctWords,double mapMultiplier,double decay)
            => (Math.Max(0,baseKillGold)+Math.Min(Math.Max(0,distinctWords),Math.Max(0,maxRewardWordCount))*Math.Max(0,goldPerWord))*mapMultiplier*decay;
        public double BossBaseGold(WordJudge.MapDefinition stage,bool finalBoss)
        {
            var entry=bossOverrides.Find(b=>b!=null && b.stageId==stage?.stageId);
            return Math.Max(0,entry!=null?entry.baseGold:finalBoss?finalBossBaseGold:ordinaryBossBaseGold);
        }
        public int GetDismantlePrice(GachaSystem.Rarity rarity)
        {
            int price=rarity==GachaSystem.Rarity.R?dismantleR:rarity==GachaSystem.Rarity.SR?dismantleSR:rarity==GachaSystem.Rarity.SSR?dismantleSSR:rarity==GachaSystem.Rarity.N?dismantleN:0;
            return Math.Min(Math.Max(0,gachaPrice),Math.Max(0,price));
        }
        public long GetEnhancementGoldCost(int targetLevel)
        {
            if(targetLevel<1 || targetLevel>Math.Max(1,maxEnhancementLevel))throw new ArgumentOutOfRangeException(nameof(targetLevel));
            return Math.Max(0,baseEnhancementCost)+(long)targetLevel*Math.Max(0,enhancementCostPerLevel);
        }
        private static EconomyBalanceSettings cached;
        public static EconomyBalanceSettings Current => cached!=null?cached:
            (cached=Resources.Load<EconomyBalanceSettings>("Economy/EconomyBalance") ?? CreateInstance<EconomyBalanceSettings>());
    }
}
