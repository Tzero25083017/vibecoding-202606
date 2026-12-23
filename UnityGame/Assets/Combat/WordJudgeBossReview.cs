using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using WordRpg.Combat;

public partial class WordJudge
{
    [Header("Unified V1 balance (Resources/Combat/CombatBalance)")]
    public CombatBalanceSettings combatBalance;
    private CombatBalanceSettings Balance => combatBalance != null ? combatBalance : CombatBalanceSettings.Current;
    private Vector2 ordinaryChargeSize;
    private bool chargeLayoutCaptured;
    private readonly List<GachaSystem.Equipment> lockedPlayerEquipment = new List<GachaSystem.Equipment>();
    private CombatStats lockedPlayerStats;
    private bool battleStatsLocked;
    private CombatStats BattleStats => battleStatsLocked ? lockedPlayerStats :
        (gachaSystem != null ? gachaSystem.FinalStats : new CombatStats(10,5,100,10));
    private void LockPlayerBattleStats()
    {
        if(battleStatsLocked)return;
        lockedPlayerStats=gachaSystem!=null?gachaSystem.FinalStats:new CombatStats(10,5,100,10);
        lockedPlayerEquipment.Clear();
        if(gachaSystem!=null)foreach(GachaSystem.EquipmentSlot slot in Enum.GetValues(typeof(GachaSystem.EquipmentSlot)))
            if(GachaSystem.IsActiveSlot(slot) && gachaSystem.GetEquipped(slot)!=null)
                lockedPlayerEquipment.Add(JsonUtility.FromJson<GachaSystem.Equipment>(JsonUtility.ToJson(gachaSystem.GetEquipped(slot))));
        battleStatsLocked=true;
    }
    private double StageNormalValue(Vector3 coefficients) => Math.Max(0,Balance.StageValue(coefficients,CurrentMap?.bigMapOrder ?? 1,CurrentMap?.stageOrder ?? 1));
    public BossBattleState BossState {get;private set;}
    public BossBattleResult LastBossResult {get;private set;}
    public event Action<BossBattleResult> BossChallengeSettled;
    private BossAttributeStore.LockedBoss lockedBoss;
    private readonly HashSet<string> bossOfficialAttempted=new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string,string> bossCorrections=new Dictionary<string,string>(StringComparer.Ordinal);
    // Tickets survive answer submission until contact damage AND existing hit feedback finish.
    private readonly HashSet<string> bossPendingAttackTickets=new HashSet<string>(StringComparer.Ordinal);
    private Coroutine bossSettlementWait;
    private bool HasPendingBossAttacks => bossPendingAttackTickets.Count>0 || isCasting || (playerAttack!=null && playerAttack.IsCasting);
    private double bossEffectiveDamage;
    private int bossInitialCorrect;
    private bool bossResultSettled=true, bossWasClearedAtStart;
    private double InitialBossAccuracy => requiredBossReviews>0 ? bossInitialCorrect/(double)requiredBossReviews : 0;
    private bool BossVictoryConditions => lockedBoss!=null && hp>0 && !HasPendingBossAttacks && bossOfficialAttempted.Count==requiredBossReviews &&
        bossEffectiveDamage>=lockedBoss.maxHP && InitialBossAccuracy>=Balance.minimumInitialAccuracy && bossCorrections.Count==0;

    private readonly Dictionary<string,WordDefinition> bossReviewDefinitions=new Dictionary<string,WordDefinition>(StringComparer.Ordinal);
    private WordDefinition activeBossReviewDefinition;
    private IEnumerable<WordDefinition> BossReviewCandidates()
    {
        EnsureProgressIndex();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        bool final=Balance.IsFinalBoss(CurrentMap);
        for(int index=0;index<maps.Count;index++)
        {
            if(!IsMapUnlocked(index))continue;
            if(final ? maps[index].bigMapId!=CurrentMap.bigMapId : index!=selectedMapIndex)continue;
            var configured=new HashSet<string>(MapWords(index),StringComparer.OrdinalIgnoreCase);
            foreach(var word in StageVocabulary(index))
            {
                if(word==null || string.IsNullOrWhiteSpace(word.wordId) || string.IsNullOrWhiteSpace(word.english) ||
                    string.IsNullOrWhiteSpace(word.japaneseMeaning) || !configured.Contains(word.english) || !seen.Add(word.wordId))continue;
                if(!progressByIdentity.TryGetValue(ProgressKey(word.wordId,LearningLanguage.English),out var record))continue;
                RefreshMastery(record);
                if(record.masteryState!=MasteryState.Unlearned)yield return word;
            }
        }
    }
    private bool HasBossReviewCandidates(){foreach(var word in BossReviewCandidates())return true;return false;}
    private void BuildBossReviewCandidates()
    {
        activeBossReviewDefinition=null;bossReviewDefinitions.Clear();
        foreach(var word in BossReviewCandidates())bossReviewDefinitions.Add(word.wordId,word);
    }
    private string ActivateBossReviewWord(string id)
    {
        activeBossReviewDefinition=bossReviewDefinitions.TryGetValue(id,out var word)?word:null;
        return activeBossReviewDefinition?.english ?? string.Empty;
    }
    private WordProgress BossRecordById(string id)
        => progressByIdentity.TryGetValue(ProgressKey(id,LearningLanguage.English),out var record)?record:null;
    private bool HasLegacyBossAttemptEvidence()
    {
        foreach(string id in bossReviewDefinitions.Keys)
        {
            var record=BossRecordById(id);
            if(record!=null && record.mapIndex==selectedMapIndex && (record.bossReviewCount>0 || record.bossReviewTimeoutCount>0))return true;
        }
        return false;
    }
    private int CompareOfficialReviewPriority(string left,string right)
    {
        var a=BossRecordById(left);var b=BossRecordById(right);
        bool freshA=a==null || (a.bossReviewCount==0 && a.bossReviewTimeoutCount==0);
        bool freshB=b==null || (b.bossReviewCount==0 && b.bossReviewTimeoutCount==0);
        int compare=freshB.CompareTo(freshA);if(compare!=0)return compare;
        bool aw=a?.lastIndependentReviewResult==IndependentReviewResult.Incorrect || a?.lastIndependentReviewResult==IndependentReviewResult.Timeout;
        bool bw=b?.lastIndependentReviewResult==IndependentReviewResult.Incorrect || b?.lastIndependentReviewResult==IndependentReviewResult.Timeout;
        compare=bw.CompareTo(aw);if(compare!=0)return compare;
        compare=(a?.lastReviewedAtUtc ?? 0).CompareTo(b?.lastReviewedAtUtc ?? 0);if(compare!=0)return compare;
        compare=(a?.masteryState==MasteryState.Mastered).CompareTo(b?.masteryState==MasteryState.Mastered);
        return compare!=0?compare:string.CompareOrdinal(left,right);
    }

    // Called only after the previous spell, its hit feedback and the answer have settled.
    private bool PrepareNextBossPhase()
    {
        if(!bossEncounterActive || lockedBoss==null)return true;
        if(BossState==BossBattleState.FAILED || BossState==BossBattleState.FINISH)return false;
        if(bossOfficialAttempted.Count<requiredBossReviews)return true;
        if(HasPendingBossAttacks)
        {
            if(bossSettlementWait==null)bossSettlementWait=StartCoroutine(WaitForBossAttacksToSettle(runGeneration));
            return false;
        }
        StopEnemyMovement();
        bossReviewOnly=true;
        if(hp<=0 || bossEffectiveDamage<lockedBoss.maxHP || InitialBossAccuracy<Balance.minimumInitialAccuracy)
        {
            ShowBattleResult(false);return false;
        }
        if(bossCorrections.Count>0)
        {
            BossState=BossBattleState.CORRECTION;
            UpdateCharge();return true;
        }
        FinishBossVictory();return false;
    }

    private IEnumerator WaitForBossAttacksToSettle(int generation)
    {
        // An event/attack condition, never a fixed flight-time delay.
        yield return null;
        while(generation==runGeneration && bossEncounterActive && !gameComplete && hp>0 && HasPendingBossAttacks)
            yield return null;
        bossSettlementWait=null;
        if(generation==runGeneration && bossEncounterActive && !gameComplete && hp>0)StartRound();
    }

    private string NextCorrectionWord()
    {
        // Original fixed order, never append to the official queue.
        foreach(string word in bossReviewPool)
            if(bossCorrections.ContainsKey("id:"+word))return ActivateBossReviewWord(word);
        return string.Empty;
    }
    private void HandleCorrectionAnswer(bool correct)
    {
        var record=GetOrCreateRecord(currentWord);
        if(record!=null)
        {
            record.bossCorrectionCount++;
            if(correct)record.bossCorrectionCorrectCount++;else record.bossCorrectionErrorCount++;
            // No independent-result/streak/first-achievement credit for an exposed answer.
            SaveLearningHistory();
        }
        if(correct)
        {
            bossCorrections.Remove(NormalWordKey(currentWord));
            isRoundActive=false;SetInput(string.Empty);QueueNextRound();
        }
        else
        {
            reviewAnswerRevealed=true;
            if(answerInput!=null)answerInput.readOnly=true;
            if(resultText!=null)resultText.text=$"訂正してください\n正解：{currentWord} ― {DefinitionFor(selectedMapIndex,currentWord)?.japaneseMeaning}";
            reviewFeedbackRoutine=StartCoroutine(NextReviewAfterFeedback(runGeneration,questionGeneration));
        }
        UpdateCharge();
    }

    private string BossProgressText()
    {
        double maximum=lockedBoss?.maxHP ?? ActiveEnemyMaxHP;
        double overkill=BossRewardMath.Overkill(bossEffectiveDamage,maximum);
        int answered=bossOfficialAttempted.Count;
        double liveAccuracy=answered>0?bossInitialCorrect/(double)answered:0;
        string liveAccuracyText=answered>0?liveAccuracy.ToString("P0"):"—";
        double value=BossRewardMath.DropValue(overkill,liveAccuracy,true,Balance,Balance.MaterialBase(CurrentMap));
        string material=$"{value:0.#}%（最大1個）";
        if(answered==0)material="—";
        string mode=BossState==BossBattleState.CORRECTION ? $"訂正：残り{bossCorrections.Count}語" : $"復習進捗：{bossOfficialAttempted.Count} / {requiredBossReviews}";
        string overkillText=BossState==BossBattleState.OVERKILL ? $"<color=#FFD45A>OVERKILL：+{overkill:0.#}%</color>" : $"OVERKILL：+{overkill:0.#}%";
        return $"{mode}　初回正答率：{liveAccuracyText}\n{ActiveEnemyName} HP {Math.Max(0,enemyHp):0}/{maximum:0}　{overkillText}\n予想強化素材：{material}（未付与）";
    }

    private void SettleBossResult(bool victory)
    {
        if(bossResultSettled || lockedBoss==null || string.IsNullOrEmpty(reviewChallengeId))return;
        victory= victory && BossVictoryConditions;
        var result=new BossBattleResult{challengeId=reviewChallengeId,stageId=CurrentMap.stageId,bigMapId=CurrentMap.bigMapId,
            language=LearningLanguage.English,configurationVersion=lockedBoss.configurationVersion,victory=victory,
            firstClear=victory&&!bossWasClearedAtStart,failureReason=victory?string.Empty:BossFailureReason(),lockedMaxHP=lockedBoss.maxHP,effectiveDamage=bossEffectiveDamage,
            overkillPercent=BossRewardMath.Overkill(bossEffectiveDamage,lockedBoss.maxHP),officialQuestionCount=requiredBossReviews,
            initialCorrectCount=bossInitialCorrect,initialWrongOrTimeoutCount=Math.Max(0,bossOfficialAttempted.Count-bossInitialCorrect),
            initialAccuracy=InitialBossAccuracy,correctionComplete=bossCorrections.Count==0,materialTier=CurrentMap.bigMapOrder};
        result.enhancementFrom=(result.materialTier-1)*5;result.enhancementTo=result.materialTier*5;
        result.materialDropValue=BossRewardMath.DropValue(result.overkillPercent,result.initialAccuracy,victory,Balance,Balance.MaterialBase(CurrentMap));
        result.guaranteedMaterials=0; // Legacy fields retained, never used to grant multiple materials.
        result.extraMaterialProbability=result.materialDropValue;
        string key="WordBeatQuest.BossResult.v1."+result.challengeId;
        // Future grants can use the same challenge ID as their idempotency key.
        if(!PlayerPrefs.HasKey(key))
        {
            result.materialRewardVersion=1;
            if(result.victory && result.materialTier>=1 && result.materialTier<=10 && !string.IsNullOrWhiteSpace(result.bigMapId))
            {
                // Roll once, persist the outcome before inventory delivery. Recovery never rerolls.
                result.materialRollValue=UnityEngine.Random.value*100.0;
                result.materialDroppedCount=result.materialDropValue>=100 || result.materialRollValue<result.materialDropValue ? 1 : 0;
                result.materialRollCompleted=true;
                GachaSystem.SaveBossMaterialSettlement(result,key);
            }
            else {PlayerPrefs.SetString(key,JsonUtility.ToJson(result));PlayerPrefs.Save();}
        }
        else result=JsonUtility.FromJson<BossBattleResult>(PlayerPrefs.GetString(key));
        bossResultSettled=true;LastBossResult=result;
        BossState=result.victory?BossBattleState.FINISH:BossBattleState.FAILED;
        if(BossChallengeSettled!=null)
            foreach(Action<BossBattleResult> callback in BossChallengeSettled.GetInvocationList())
                try{callback(result);}catch(Exception exception){Debug.LogException(exception);}
    }
    private string BossFailureReason()
    {
        if(hp<=0)return "HP不足";
        var reasons=new List<string>();
        if(lockedBoss!=null && bossEffectiveDamage<lockedBoss.maxHP)reasons.Add("ダメージ不足");
        if(InitialBossAccuracy<Balance.minimumInitialAccuracy)reasons.Add("正答率不足");
        return reasons.Count>0?string.Join("・",reasons):"挑戦中断";
    }
    private string BossResultText(BossBattleResult result)
    {
        string reason=result.victory?string.Empty:$"失敗理由：{result.failureReason}\n";
        string legacy=result.configurationVersion=="legacy-preserved" ? "\n旧属性スナップショット使用中（題量適配前）" : string.Empty;
        return reason+$"Boss最大HP：{result.lockedMaxHP:0.##}\n累計有効ダメージ：{result.effectiveDamage:0.##}\n初回正解：{result.initialCorrectCount} / {result.officialQuestionCount}\n初回正答率：{result.initialAccuracy:P0}\nOVERKILL：+{result.overkillPercent:0.#}%\n素材ドロップ率：{result.materialDropValue:0.#}%\n{BossMaterialResultText(result)}"+legacy;
    }
    private string BossMaterialResultText(BossBattleResult result)
    {
        if(!result.victory)return "強化素材：0個";
        if(result.materialRewardVersion!=1)return "旧結算：素材付与なし";
        if(!result.materialRollCompleted)return "素材の設定を確認してください。";
        int count=gachaSystem!=null?gachaSystem.GetClaimedBossMaterial(result.challengeId):-1;
        string name=gachaSystem!=null?gachaSystem.GetMaterialName(result.bigMapId):"強化石";
        string chapter=gachaSystem!=null?gachaSystem.Economy.GetMaterialChapterName(result.bigMapId):$"第{result.materialTier}章";
        long owned=gachaSystem!=null?gachaSystem.GetMaterialCount(result.bigMapId):0;
        return $"所属大マップ：{chapter}\n{name}："+(count>=0?$"今回 {count}個 ／ 所持 {owned}個":"保存待ち（再起動時に再試行）");
    }
    private readonly List<Graphic> battleGraphicsHiddenForResult=new List<Graphic>();
    private bool inputHiddenForResult, inputWasInteractable;
    private void HideBattleUIForResult()
    {
        HideBattleGraphic(wordText);HideBattleGraphic(resultText);HideBattleGraphic(timerText);
        HideBattleGraphic(chargeText);HideBattleGraphic(hpText);HideBattleGraphic(scoreText);HideBattleGraphic(modeText);
        if(resultUI!=null)foreach(var label in resultUI.GetComponentsInChildren<TMP_Text>(true))
        {
            if(label==resultSummaryText || label.GetComponentInParent<Button>(true)!=null || !label.enabled)continue;
            label.enabled=false;battleGraphicsHiddenForResult.Add(label);
        }
        if(answerInput!=null)
        {
            if(!inputHiddenForResult){inputWasInteractable=answerInput.interactable;inputHiddenForResult=true;}
            answerInput.DeactivateInputField();answerInput.interactable=false;
            foreach(var graphic in answerInput.GetComponentsInChildren<Graphic>(true))HideBattleGraphic(graphic);
        }
    }
    private void HideBattleGraphic(Graphic graphic)
    {
        if(graphic==null || !graphic.enabled || (resultUI!=null && graphic.transform.IsChildOf(resultUI.transform)))return;
        graphic.enabled=false;battleGraphicsHiddenForResult.Add(graphic);
    }
    private void RestoreBattleUIAfterResult()
    {
        foreach(var graphic in battleGraphicsHiddenForResult)if(graphic!=null)graphic.enabled=true;
        battleGraphicsHiddenForResult.Clear();
        if(inputHiddenForResult && answerInput!=null)answerInput.interactable=inputWasInteractable;
        inputHiddenForResult=false;
    }
    private void LayoutBossResult()
    {
        if(resultSummaryText!=null)
        {
            var rect=resultSummaryText.rectTransform;
            rect.anchorMin=new Vector2(.1f,.28f);rect.anchorMax=new Vector2(.9f,.91f);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            resultSummaryText.alignment=TextAlignmentOptions.Top;
            resultSummaryText.enableAutoSizing=true;resultSummaryText.fontSizeMin=16;resultSummaryText.fontSizeMax=28;
            resultSummaryText.margin=new Vector4(12,10,12,10);resultSummaryText.raycastTarget=false;
        }
        // Both are existing functional buttons, with their Inspector onClick listeners intact.
        RestoreBossResultButton("RetryButton","RETRY",.21f);
        RestoreBossResultButton("MainMenuButton","MAIN MENU",.13f);
    }

    private void RestoreBossResultButton(string name,string fallbackText,float verticalAnchor)
    {
        var root=resultUI.transform.Find(name);
        if(root==null)return;
        if(root is RectTransform rect)
        {
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,verticalAnchor);rect.anchoredPosition=Vector2.zero;
        }
        foreach(var label in root.GetComponentsInChildren<TMP_Text>(true))
        {
            label.enabled=true;label.raycastTarget=false;
            if(string.IsNullOrWhiteSpace(label.text))label.text=fallbackText;
            battleGraphicsHiddenForResult.Remove(label);
        }
    }

}
