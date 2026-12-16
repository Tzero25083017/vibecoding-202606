using System;
using UnityEngine;

namespace WordRpg.Combat
{
    [CreateAssetMenu(menuName="Word RPG/Combat Balance")]
    public sealed class CombatBalanceSettings : ScriptableObject
    {
        public string configurationVersion = "V2-boss-20-30";
        public Vector3 normalHP = new Vector3(40,25,2);
        public Vector3 normalATK = new Vector3(5,3,.3f);
        public Vector3 normalDEF = new Vector3(0,5,.5f);
        public Vector3 bossHP = new Vector3(600,350,30);
        public Vector3 bossATK = new Vector3(8,5,.5f);
        public Vector3 bossDEF = new Vector3(5,6,.5f);
        public Vector3 standardATK = new Vector3(20,15,1);
        public Vector3 standardEffectiveHP = new Vector3(150,65,5);
        [HideInInspector] public int officialReviewWords = 50; // Legacy serialized value, no longer a question target.
        [Min(1)] public int ordinaryBossReviewWords = 20;
        [Min(1)] public int finalBossReviewWords = 30;
        [Min(1)] public int bossHPReferenceWords = 50;
        [Min(0)] public float finalBossBaseMaterialValue = 20;
        [Tooltip("Only these temporary stable stage IDs may upgrade legacy, unadapted locks once.")]
        public System.Collections.Generic.List<string> legacyTestStageIds = new System.Collections.Generic.List<string>();
        public bool IsFinalBoss(WordJudge.MapDefinition stage) => stage!=null && (stage.isFinalBoss || stage.stageOrder==10);
        public int ReviewTarget(WordJudge.MapDefinition stage) => Math.Max(1,IsFinalBoss(stage)?finalBossReviewWords:ordinaryBossReviewWords);
        public double MaterialBase(WordJudge.MapDefinition stage) => Math.Max(0,IsFinalBoss(stage)?finalBossBaseMaterialValue:baseMaterialValue);
        public double AdaptedBossBaseHP(WordJudge.MapDefinition stage,int questions)
        {
            double reference=StageValue(bossHP,stage.bigMapOrder,stage.stageOrder);
            double count=adaptHPToQuestionCount?Math.Min(ReviewTarget(stage),Math.Max(1,questions)):ReviewTarget(stage);
            return Math.Max(1,Math.Round(reference*Math.Min(1,count/Math.Max(1,bossHPReferenceWords)),MidpointRounding.AwayFromZero));
        }
        [Range(0,1)] public float minimumInitialAccuracy = .6f;
        public bool adaptHPToQuestionCount = true;
        [Min(0)] public float hpGrowthExponent = .4f, attackGrowthExponent = .2f;
        [Min(0)] public float baseMaterialValue = 10;
        public Vector3 overkillThresholds = new Vector3(100,300,1000);
        public Vector4 overkillRates = new Vector4(.20f,.15f,.10f,.05f);
        public double StageValue(Vector3 coefficients, int map, int stage)
            => coefficients.x + coefficients.y*(Mathf.Clamp(map,1,10)-1) + coefficients.z*(Mathf.Clamp(stage,1,10)-1);
        private static CombatBalanceSettings cached;
        public static CombatBalanceSettings Current => cached != null ? cached :
            (cached = Resources.Load<CombatBalanceSettings>("Combat/CombatBalance") ?? CreateInstance<CombatBalanceSettings>());
    }

    public static class BossRewardMath
    {
        public static double Overkill(double damage,double maximumHP)
            => maximumHP>0 ? Math.Max(0,(damage/maximumHP-1)*100) : 0;
        // Pure calculation, percentage points. No random draw, inventory mutation or material grant.
        public static double DropValue(double overkill,double initialAccuracy,bool settledVictory,CombatBalanceSettings c,double? baseValue=null)
        {
            if(!settledVictory)return 0;
            double a=Math.Max(0,c.overkillThresholds.x), b=Math.Max(a,c.overkillThresholds.y), d=Math.Max(b,c.overkillThresholds.z);
            double x=Math.Max(0,overkill);
            double bonus=Math.Min(x,a)*Math.Max(0,c.overkillRates.x)
                +Math.Min(Math.Max(0,x-a),b-a)*Math.Max(0,c.overkillRates.y)
                +Math.Min(Math.Max(0,x-b),d-b)*Math.Max(0,c.overkillRates.z)
                +Math.Max(0,x-d)*Math.Max(0,c.overkillRates.w);
            return Math.Max(0,Math.Min(100,(Math.Max(0,baseValue ?? c.baseMaterialValue)+bonus)*Math.Max(0,Math.Min(1,initialAccuracy))));
        }
    }

    public enum BossBattleState { NORMAL, OVERKILL, CORRECTION, FINISH, FAILED }
    [Serializable]
    public sealed class BossBattleResult
    {
        public string challengeId,stageId,bigMapId,configurationVersion;
        public string failureReason; // Additive result field; old records remain readable.
        public int materialRewardVersion,materialDroppedCount;
        public bool materialRollCompleted;
        public double materialRollValue;
        public WordJudge.LearningLanguage language;
        public bool victory,firstClear,correctionComplete;
        public double lockedMaxHP,effectiveDamage,overkillPercent,initialAccuracy,materialDropValue,guaranteedMaterials,extraMaterialProbability;
        public int officialQuestionCount,initialCorrectCount,initialWrongOrTimeoutCount,materialTier,enhancementFrom,enhancementTo;
    }
}
