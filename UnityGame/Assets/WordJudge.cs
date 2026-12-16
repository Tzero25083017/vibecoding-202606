using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Controls the word-spell combat loop.</summary>
public partial class WordJudge : MonoBehaviour
{
    public enum LearningLanguage { English = 0, Japanese = 1 }
    public enum MasteryState { Unlearned = 0, Learning = 1, Reviewing = 2, Mastered = 3 }
    public enum IndependentReviewResult { Unknown = 0, Correct = 1, Incorrect = 2, Timeout = 3 }
    public enum FirstLearningReward { FirstLearning = 0, FirstIndependentReview = 1, FirstMastery = 2 }

    [System.Serializable]
    public class LearningPolicy
    {
        [Min(1)] public int masteryCorrectChallenges = 3;
        [Range(0,100)] public float newWordPercent = 60;
        [Range(0,100)] public float developingWordPercent = 30;
        [Range(0,100)] public float masteredWordPercent = 10;
        public float[] Weights()
        {
            float[] result = { newWordPercent, developingWordPercent, masteredWordPercent };
            float sum = 0;
            for (int i=0;i<result.Length;i++)
            {
                if (float.IsNaN(result[i]) || float.IsInfinity(result[i]) || result[i]<0) result[i]=0;
                sum+=result[i];
            }
            return sum>0 ? result : new float[] {60,30,10};
        }
    }

    [System.Serializable]
    public class WordProgress
    {
        public string word;
        // Additive identity fields; old saves default to English and retain spelling/map lookup.
        public string wordId;
        public LearningLanguage language = LearningLanguage.English;
        public int mapIndex = -1;
        public int correctCount;
        public int mistakeCount;
        public int timeoutCount;
        // Legacy counters above remain intact; their original mode cannot be reconstructed.
        public int learningCount;
        public int learningCorrectCount;
        public int learningErrorCount;
        public int learningMistakeAttempts;
        public int learningTimeoutCount;
        public int bossReviewCount;
        public int bossReviewCorrectCount;
        public int bossReviewErrorCount;
        public int bossReviewTimeoutCount;
        public int bossTimeoutsIncludedInErrors; // New timeouts already counted by independent errors.
        public int bossCorrectionCount, bossCorrectionCorrectCount, bossCorrectionErrorCount;
        public int consecutiveIndependentReviewCorrect;
        public long firstLearnedAtUtc;
        public long lastLearnedAtUtc;
        public long lastReviewedAtUtc;
        public IndependentReviewResult lastIndependentReviewResult;
        public MasteryState masteryState;
        public string lastMasteryCreditChallengeId;
        public string lastFailedReviewChallengeId;
        // Achievement latches survive later mistakes; claim flags are never reset by demotion.
        public bool firstLearningAchieved;
        public bool firstIndependentReviewAchieved;
        public bool firstMasteryAchieved;
        public bool firstLearningRewardClaimed;
        public bool firstIndependentReviewRewardClaimed;
        public bool firstMasteryRewardClaimed;
    }

    [System.Serializable]
    private class WordProgressSave
    {
        public int version = 4;
        public List<WordProgress> records = new List<WordProgress>();
    }

    [System.Serializable]
    public class EnemyProfile
    {
        public string displayName = "Enemy";
        [Min(1)] public int maxHP = 100;
        [Min(0)] public int attackDamage = 10;
        [Min(0.1f)] public float approachTime = 5f;
        [Tooltip("Use -1 to keep GachaSystem's normal kill reward.")]
        public int killReward = -1;
        [Tooltip("Boss profiles are used only by the explicit challenge button.")]
        public bool isBoss;
    }

    [System.Serializable]
    public class WordDefinition : ISerializationCallbackReceiver
    {
        [Tooltip("Permanent lexical ID. Keep this value when reordering or moving a word between maps; do not derive it from spelling or map numbers.")]
        public string wordId;
        public string english;
        public string japaneseMeaning; // Existing serialized name retained.
        public string kana;
        public string romaji;
        public string partOfSpeech;
        [Tooltip("Optional language-specific level; empty means unclassified.")]
        public string englishLevel;
        public string japaneseLevel;
        public string category;
        public string phonetic;
        public AudioClip pronunciation;
        [InspectorName("English Accepted Answers")]
        public string[] acceptedAnswers; // Existing English answers, intentionally not renamed.
        public string[] japaneseAcceptedAnswers = new string[0];
        public string[] romajiAcceptedAnswers = new string[0];

        // Alias for future language-aware readers. There is only one serialized English-answer array.
        public string[] EnglishAcceptedAnswers
        {
            get => acceptedAnswers ?? System.Array.Empty<string>();
            set => acceptedAnswers = value;
        }

        public void OnBeforeSerialize()
        {
            // Allocate once on first save. Existing IDs are never regenerated, including after content edits.
            if (string.IsNullOrWhiteSpace(wordId)) wordId = System.Guid.NewGuid().ToString("N");
        }
        public void OnAfterDeserialize() { } // Reading old data never rewrites its identity or content.
    }

    [System.Serializable]
    public class MapDefinition : ISerializationCallbackReceiver
    {
        [Tooltip("Permanent sub-stage ID. Keep this ID when reordering stages.")]
        public string stageId;
        public string bigMapId;
        [Min(1)] public int bigMapOrder = 1;
        [Min(1)] public int stageOrder = 1;
        [Tooltip("Explicit final Boss override; stage order 10 is also a final Boss.")] public bool isFinalBoss;
        public List<string> wordIds = new List<string>();
        [Tooltip("Empty means the final stage; no next stage is created automatically.")]
        public string nextStageId;
        public void OnBeforeSerialize()
        {
            if (string.IsNullOrWhiteSpace(stageId)) stageId = System.Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(bigMapId)) bigMapId = System.Guid.NewGuid().ToString("N");
        }
        public void OnAfterDeserialize() { }
        public string displayName = "Map";
        public string[] words;
        public List<WordDefinition> vocabulary = new List<WordDefinition>();
        [Min(1)] public int normalEnemiesBeforeBoss = 3;
        public EnemyProfile normalEnemy = new EnemyProfile();
        public EnemyProfile bossEnemy = new EnemyProfile { displayName = "Boss", isBoss = true };
    }

    [Header("UI")]
    public TextMeshProUGUI wordText;
    public TMP_InputField answerInput;
    public TextMeshProUGUI resultText;
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI chargeText;
    public TextMeshProUGUI hpText;
    public TextMeshProUGUI scoreText;
    public GameObject resultUI;

    [Header("Battle")]
    public GameObject enemy;
    public Transform hitZone;
    [Min(1)] public int playerMaxHP = 100;
    [Min(1)] public int enemyMaxHP = 100;
    [Min(0)] public int enemyAttackDamage = 10;
    [Min(0.1f)] public float enemyApproachTime = 5f;
    [Min(0f)] public float nextRoundDelay = 0.65f;
    public PlayerAttack playerAttack;
    public GachaSystem gachaSystem;

    [Header("Enemy profiles (optional)")]
    [Tooltip("Add normal and boss profiles here. A boss is marked with Is Boss.")]
    public List<EnemyProfile> enemyProfiles = new List<EnemyProfile>();
    public bool cycleEnemyProfiles;

    [Header("Boss flow")]
    [Min(1)] public int normalEnemiesBeforeBoss = 3;
    [Tooltip("When enabled, the boss automatically appears after the normal-enemy count is reached.")]
    public bool enableBossSequence = false; // Legacy serialized field; automatic Boss entry is retired.

    [Header("Independent Boss challenge / growth")]
    public BossProgression.Settings bossGrowth = new BossProgression.Settings();
    public Sprite firstMapBossSprite;
    [Range(1.5f,2f)] public float firstMapBossScale = 1.75f;
    public string firstMapBossName = "ファラオ・マミー";
    public string firstMapBossStageId;

    [Header("Maps")]
    [Tooltip("Maps are unlocked in order when their Boss is defeated.")]
    public List<MapDefinition> maps = new List<MapDefinition>();

    [Header("Feedback")]
    public AudioSource audioSource;
    public AudioClip perfectSE;
    public AudioClip missSE;
    public AudioClip gameOverSE;

    [Header("Temporary word list")]
    public string[] words = { "game", "music", "magic", "player", "enemy", "market", "system", "power", "attack", "battle", "monster", "rhythm" };

    [Header("Learning history")]
    [Tooltip("Keeps word performance between play sessions for future Boss review rounds.")]
    public bool saveLearningHistory = true;
    [Tooltip("Shows the current word's saved learning record below combat feedback. Turn this off after testing if preferred.")]
    public bool showLearningStatus = true;

    [Header("Learning policy / mastery")]
    public LearningPolicy learningPolicy = new LearningPolicy();
    private readonly List<string> normalLearningQueue = new List<string>();
    private string reviewChallengeId;
    private readonly Dictionary<string,WordProgress> progressByIdentity = new Dictionary<string,WordProgress>(System.StringComparer.Ordinal);
    private bool progressIndexReady;
    private readonly Dictionary<int,Dictionary<string,string>> vocabularyIds = new Dictionary<int,Dictionary<string,string>>();

    [Header("Normal learning round goals")]
    [Min(1)] public int normalKillGoal = 10;
    [Min(1)] public int normalDistinctWordGoal = 20;
    [HideInInspector] public int normalDistinctWordsPerEnemy = 2; // Legacy value; no minimum attacks required.
    private readonly HashSet<string> normalRunWords = new HashSet<string>(System.StringComparer.Ordinal);
    private readonly HashSet<string> normalEnemyWords = new HashSet<string>(System.StringComparer.Ordinal);
    private int normalActualWordGoal, normalActualEnemyWordGoal;
    private int normalAvailableWordCount, normalCompletedQuestions, normalCleanAnswers, normalTimedOutQuestions;
    private Button learningReturnButton;

    [Header("Learning / review presentation")]
    [Min(.5f)] public float reviewErrorDisplaySeconds = 1.8f;
    [Tooltip("Optional existing pronunciation source. Without a configured clip, no speech is fabricated.")]
    public AudioSource pronunciationSource;
    private bool ownsPronunciationSource;
    private bool pronunciationPaused;
    private TextMeshProUGUI modeText;
    private bool studyUIReady;
    private Vector2 originalInputPosition, originalInputSize, originalInputAnchorMin, originalInputAnchorMax;
    private Color originalInputColor;
    private bool reviewAnswerRevealed;
    private Coroutine reviewFeedbackRoutine;
    private readonly Queue<string> bossQuestionQueue = new Queue<string>();
    private int questionGeneration;

    private int runGeneration;
    private int enemyGeneration;
    private int lastSpellHitFrame = -1;
    private Coroutine focusRoutine;
    private int hp;
    private double enemyHp;
    private int appliedMaxHP;
    private int score;
    private int currentIndex = -1;
    private string currentWord = string.Empty;
    private float timeLeft;
    private bool isRoundActive;
    private bool isFilteringInput;
    private bool isCasting;
    private int incorrectInputCount;
    private int mistakesForCurrentWord;
    private int defeatedNormalEnemyCount;
    private int bossWordIndex = -1;
    private EnemyProfile activeEnemyProfile;
    private bool bossEncounterActive;
    private bool bossReviewOnly;
    private bool bossFinalizing;
    private Dictionary<string,WordDefinition> vocabularyById;
    private readonly HashSet<string> bossReviewedWords = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private string[] bossReviewPool = new string[0];
    private int requiredBossReviews;
    private bool learningHistoryLoaded;
    private bool battlePrepared;
    private bool bossRequestedOnStart;
    private bool bossUnlockNotice;
    private bool gameComplete;
    private bool mapProgressLoaded;
    private bool unlockedNextMapThisRun;
    private int unlockedMapIndex;
    private int selectedMapIndex;
    private Coroutine nextRoundCoroutine;
    private WordProgressSave learningHistory = new WordProgressSave();
    private TextMeshProUGUI resultSummaryText;
    private long runStartCoins;

    private const string LearningHistoryKey = "WordBeatQuest.WordProgress.v1";
    private const string MapUnlockKey = "WordBeatQuest.UnlockedMapIndex.v1";

    public bool IsGameOver() => hp <= 0;
    public bool IsGameComplete => gameComplete;
    public bool IsBossBattle => bossEncounterActive || bossRequestedOnStart;
    public bool IsRoundActive => isRoundActive;
    public int IncorrectInputCount => incorrectInputCount;
    public int MapCount
    {
        get
        {
            EnsureDefaultMaps();
            return maps.Count;
        }
    }
    public int SelectedMapIndex => selectedMapIndex;

    private void OnEnable()
    {
        if (answerInput != null)
        {
            answerInput.onValidateInput += ValidateCharacter;
            answerInput.onValueChanged.AddListener(ValidateInput);
            answerInput.onSubmit.AddListener(SubmitReviewAnswer);
        }
        if (gachaSystem != null) gachaSystem.EquipmentChanged += HandleEquipmentChanged;
    }

    private void OnDisable()
    {
        if (answerInput != null)
        {
            answerInput.onValidateInput -= ValidateCharacter;
            answerInput.onValueChanged.RemoveListener(ValidateInput);
            answerInput.onSubmit.RemoveListener(SubmitReviewAnswer);
        }
        CancelBattle();
        if (modeText != null) modeText.gameObject.SetActive(false);
        if (gachaSystem != null) gachaSystem.EquipmentChanged -= HandleEquipmentChanged;
    }

    private void Start()
    {
        OpeningManager.SupportJapanese(resultText);
        LoadLearningHistory();
        EnsureMapProgressLoaded();
        if (!battlePrepared) ResetGame();
    }

    private void LateUpdate()
    {
        if (pronunciationSource != null)
        {
            bool paused = Time.timeScale <= 0f;
            if (paused != pronunciationPaused)
            {
                pronunciationPaused = paused;
                if (paused) pronunciationSource.Pause(); else pronunciationSource.UnPause();
            }
        }
        if (bossReviewOnly) return;
        if ((!isRoundActive && !isCasting) || Time.timeScale == 0f || lastSpellHitFrame == Time.frameCount) return;
        EnemyMove mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (mover != null && mover.State != EnemyMove.BehaviourState.Approaching &&
            mover.State != EnemyMove.BehaviourState.WaitingForHit) return;
        timeLeft = mover != null ? mover.RemainingApproachTime : Mathf.Max(0f, timeLeft - Time.deltaTime);
        UpdateTimer();
        if (timeLeft <= 0f) EnemyAttack();
    }

    /// <summary>Starts one enemy approach and presents a new word.</summary>
    public void StartRound()
    {
        if (bossRequestedOnStart)
        {
            bossRequestedOnStart = false;
            RequestBossChallenge();
            return;
        }
        if (!isActiveAndEnabled || IsGameOver() || gameComplete || isCasting) return;
        if (!bossEncounterActive && normalAvailableWordCount == 0) { FinishNormalLearning(true); return; }
        if (ActiveBaseWords == null || ActiveBaseWords.Length == 0) return;

        if (bossEncounterActive && !PrepareNextBossPhase()) return;
        LockPlayerBattleStats();
        StopNextRoundCoroutine();
        StopReviewFeedback();
        EnsureStudyUI();
        if (enemyHp <= 0 && !bossReviewOnly)
        {
            enemyGeneration++;
            if (!bossEncounterActive) { normalEnemyWords.Clear();normalEnemyGoldSettled=false; }
            SelectEnemyProfile();
            enemyHp = ActiveEnemyMaxHP;
        }

        string[] activeWordPool = GetActiveWordPool();
        if (activeWordPool == null || activeWordPool.Length == 0) { QueueNextRound(); return; }
        currentWord = SelectQuestion(activeWordPool);
        if (string.IsNullOrEmpty(currentWord)) { QueueNextRound(); return; }
        mistakesForCurrentWord = 0;
        if (enemy != null && !bossReviewOnly)
        {
            enemy.SetActive(true);
            EnemyMove enemyMove = enemy.GetComponent<EnemyMove>();
            if (enemyMove != null)
            {
                enemyMove.attackTarget = playerAttack != null ? playerAttack.transform : null;
                enemyMove.arriveTime = ActiveEnemyApproachTime;
                enemyMove.SetHealth(enemyHp, ActiveEnemyMaxHP);
                enemyMove.ResetMove();
            }
        }

        isRoundActive = true;
        timeLeft = ActiveEnemyApproachTime;
        ConfigureStudyInput();
        PresentQuestion();
        if (resultText != null)
            resultText.text = bossEncounterActive ? (BossState==WordRpg.Combat.BossBattleState.CORRECTION ? "間違えた単語を訂正してください。" : bossReviewOnly ? "<color=#FFD45A>OVERKILL</color> 残りの正式問題を続けてください。" : string.Empty) : string.Empty;
        SetInput(string.Empty);
        UpdateCharge();
        UpdateTimer();
        FocusAnswerInput();
    }

    private char ValidateCharacter(string text, int position, char character)
    {
        if (!isRoundActive || isCasting || reviewAnswerRevealed || Time.timeScale == 0f || string.IsNullOrEmpty(currentWord))
            return '\0';
        // Boss input is native editable text; no per-character answer comparison or target-length limit.
        if (bossEncounterActive) return character;
        bool valid = position >= 0 && position <= text.Length && text.Length < currentWord.Length;
        if (valid)
        {
            string candidate = text.Insert(position, char.ToLowerInvariant(character).ToString());
            valid = currentWord.StartsWith(candidate, System.StringComparison.OrdinalIgnoreCase);
            if (!valid && position < currentWord.Length &&
                char.ToLowerInvariant(character) == currentWord[position])
            {
                // Preserve TMP selection and native deletions; permit repair at the first gap.
                int prefix = 0;
                while (prefix < text.Length && prefix < currentWord.Length &&
                    char.ToLowerInvariant(text[prefix]) == currentWord[prefix]) prefix++;
                valid = position == prefix;
            }
        }
        if (valid) return char.ToLowerInvariant(character);
        incorrectInputCount++;
        var record = GetOrCreateRecord(currentWord);
        if (record != null)
        {
            TouchNormalStudy(record);
            record.learningErrorCount++;
            if (mistakesForCurrentWord == 0) record.learningMistakeAttempts++;
            SaveLearningHistory();
        }
        mistakesForCurrentWord++;
        if (resultText != null) resultText.text = "入力が違います。表示された単語を確認してください。";
        return '\0';
    }

    private void ValidateInput(string rawInput)
    {
        if (isFilteringInput || !isRoundActive || isCasting || reviewAnswerRevealed || Time.timeScale == 0f || string.IsNullOrEmpty(currentWord)) return;
        UpdateCharge();
        if (bossEncounterActive) return; // Only Enter submits a review answer.
        if (string.Equals(rawInput, currentWord, System.StringComparison.OrdinalIgnoreCase)) CompleteWord();
    }

    private void CompleteWord()
    {
        if (!isRoundActive || isCasting) return;
        isRoundActive = false;
        isCasting = true;
        RecordWordSuccess(currentWord, mistakesForCurrentWord);
        if (!bossEncounterActive)
        {
            normalRunWords.Add(NormalWordKey(currentWord));
            normalCompletedQuestions++;
            if (mistakesForCurrentWord == 0) normalCleanAnswers++;
            UpdateNormalLearningProgress();
        }
        if (bossEncounterActive) { bossReviewedWords.Add(NormalWordKey(currentWord)); UpdateCharge(); }
        if (!bossEncounterActive) SetInput(currentWord);
        if (playerAttack != null) playerAttack.SetCharge(1f);
        if (answerInput != null) answerInput.readOnly = true;

        if (resultText != null) resultText.text = "魔法を発動！";

        double damageAtCast = WordRpg.Combat.CombatStats.Damage(BattleStats.ATK, ActiveEnemyDefense);
        int run = runGeneration;
        int encounter = enemyGeneration;
        bool consumed = false;
        string bossAttackTicket = bossEncounterActive ? System.Guid.NewGuid().ToString("N") : null;
        if(bossAttackTicket!=null)bossPendingAttackTickets.Add(bossAttackTicket);
        System.Action hit = () =>
        {
            if (consumed || run != runGeneration || encounter != enemyGeneration ||
                !isCasting || IsGameOver() || gameComplete || (!bossEncounterActive && enemyHp <= 0) ||
                enemy == null || !enemy.activeInHierarchy) return;
            consumed = true;
            ResolveSpellHit(damageAtCast,bossAttackTicket);
        };
        System.Action canceled = () =>
        {
            if (run != runGeneration || encounter != enemyGeneration || !isCasting) return;
            if(bossAttackTicket!=null)bossPendingAttackTickets.Remove(bossAttackTicket);
            isCasting = false;
            if(bossEncounterActive && (enemy==null || !enemy.activeInHierarchy)) { ShowBattleResult(false); return; }
            if (!bossEncounterActive && NormalLearningGoalsMet) { FinishNormalLearning(); return; }
            if (enemy == null)
            {
                CancelBattle();
                return;
            }
            if (!enemy.activeInHierarchy) enemyHp = 0;
            QueueNextRound();
        };
        if (playerAttack != null) playerAttack.CastAt(enemy != null ? enemy.transform : null, hit, canceled);
        else hit();
    }

    private void ResolveSpellHit(double damage,string bossAttackTicket = null)
    {
        lastSpellHitFrame = Time.frameCount;
        StopEnemyMovement();
        if (playerAttack != null && playerAttack.impactSE != null) playerAttack.PlayImpactSound();
        else if (audioSource != null && perfectSE != null) audioSource.PlayOneShot(perfectSE);
        StartCoroutine(ResolveSpellHitRoutine(damage,bossAttackTicket));
    }

    private IEnumerator ResolveSpellHitRoutine(double damage,string bossAttackTicket = null)
    {
        if (!bossEncounterActive)
        {
            // The per-enemy condition is committed only by this generation-checked actual hit.
            normalEnemyWords.Add(NormalWordKey(currentWord));
            enemyHp = System.Math.Max(0,enemyHp-damage);
        }
        else { bossEffectiveDamage += damage; enemyHp = System.Math.Max(0, enemyHp - damage); }
        if (bossEncounterActive) UpdateCharge();
        score += 100;
        UpdateScoreText();
        if (gachaSystem != null) gachaSystem.RequestAttackEffect();

        bool enemyDefeated = enemyHp == 0;
        bool bossDefeated = enemyDefeated && bossEncounterActive;
        if (resultText != null)
        {
            string hitMessage = enemyDefeated
                ? $"魔法が命中！\n敵を倒した！"
                : $"魔法が命中！  {damage}ダメージ\n{ActiveEnemyName} HP {enemyHp}/{ActiveEnemyMaxHP}";
            if (bossDefeated && bossReviewedWords.Count < requiredBossReviews) hitMessage = "ボスのHPが0になりました。残りの復習を完了してください。";
            resultText.text = hitMessage + (bossUnlockNotice ? "\n通常学習クリア！ マップ選択でBOSS戦が解放されました。" : "");
            bossUnlockNotice = false;
        }

        EnemyMove enemyMove = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (bossDefeated)
        {
            bossReviewOnly = true;
            BossState = WordRpg.Combat.BossBattleState.OVERKILL;
            if (enemyMove != null)
            {
                enemyMove.SetHealth(0,ActiveEnemyMaxHP);
                yield return enemyMove.PlayHitFeedback();
                enemyMove.StopMove();
            }
            while (playerAttack != null && playerAttack.IsCasting) yield return null;
            if(bossAttackTicket!=null)bossPendingAttackTickets.Remove(bossAttackTicket);
            isCasting = false;
            UpdateCharge();
            QueueNextRound();
            yield break;
        }
        if (enemyDefeated)
        {
            RewardNormalEnemyGold();
            if (enemyMove != null) yield return enemyMove.PlayDefeatFeedback();
            else if (enemy != null) enemy.SetActive(false);
            enemyHp = 0;
            defeatedNormalEnemyCount++;
            UpdateNormalLearningProgress();
        }
        else if (enemyMove != null)
        {
            enemyMove.SetHealth(enemyHp, ActiveEnemyMaxHP);
            yield return enemyMove.PlayHitFeedback();
        }

        while (playerAttack != null && playerAttack.IsCasting) yield return null;
        if(bossAttackTicket!=null)bossPendingAttackTickets.Remove(bossAttackTicket);
        isCasting = false;
        // Death feedback, the hit, and the existing single reward have all settled before completion.
        if (!bossEncounterActive && NormalLearningGoalsMet) { FinishNormalLearning(); yield break; }
        if (enemyDefeated) QueueNextRound();
        else StartRound();
    }

    private void EnemyAttack()
    {
        if (bossReviewOnly || enemyHp <= 0 || gameComplete || IsGameOver()) return;
        if (isCasting)
        {
            // A projectile in flight does not suspend the enemy's own attack cycle.
            ApplyEnemyDamage();
            if (IsGameOver())
            {
                ShowBattleResult(false);
                if (audioSource != null && gameOverSE != null) audioSource.PlayOneShot(gameOverSE);
                if (enemy != null) enemy.SetActive(false);
                return;
            }
            EnemyMove mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
            if (mover != null) mover.ResetMove();
            timeLeft = ActiveEnemyApproachTime;
            return;
        }
        if (!isRoundActive) return;
        isRoundActive = false;
        bool alreadyAnsweredWrong = reviewAnswerRevealed;
        if (!alreadyAnsweredWrong) RecordWordTimeout(currentWord, mistakesForCurrentWord);
        string reviewFeedback = null;
        if (bossEncounterActive)
        {
            var definition = DefinitionFor(selectedMapIndex,currentWord);
            reviewFeedback = (alreadyAnsweredWrong ? "不正解" : "時間切れ")+$"\n正解：{currentWord} ― {definition?.japaneseMeaning}";
        }
        StopReviewFeedback();
        StopEnemyMovement();
        if (reviewFeedback != null && resultText != null) resultText.text = reviewFeedback;
        if (answerInput != null) answerInput.readOnly = true;
        StartCoroutine(EnemyAttackRoutine(reviewFeedback));
    }

    private Coroutine ApplyEnemyDamage()
    {
        int defense = BattleStats.DEF;
        int damage = WordRpg.Combat.CombatStats.Round(WordRpg.Combat.CombatStats.Damage(ActiveEnemyAttackDamage, defense));
        hp = damage >= hp ? 0 : hp - damage;
        UpdateHpText();
        return playerAttack != null ? playerAttack.PlayDamageFeedback() : null;
    }

    private IEnumerator EnemyAttackRoutine(string reviewFeedback = null)
    {
        int defense = BattleStats.DEF;
        int damage = WordRpg.Combat.CombatStats.Round(WordRpg.Combat.CombatStats.Damage(ActiveEnemyAttackDamage, defense));
        bool hitApplied = false;
        Coroutine playerHitFeedback = null;
        System.Action applyDamage = () =>
        {
            hitApplied = true;
            playerHitFeedback = ApplyEnemyDamage();
        };

        EnemyMove enemyMove = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (enemyMove != null) yield return enemyMove.PlayAttackFeedback(applyDamage);
        else applyDamage();
        if (!hitApplied) yield break;
        if (playerHitFeedback != null) yield return playerHitFeedback;

        EnemyMove returningEnemy = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (returningEnemy != null) returningEnemy.ReturnToStart();
        SetInput(string.Empty);
        UpdateCharge();

        if (audioSource != null && missSE != null) audioSource.PlayOneShot(missSE);
        if (hp <= 0)
        {
            ShowBattleResult(false);
            if (audioSource != null && gameOverSE != null) audioSource.PlayOneShot(gameOverSE);
            if (enemy != null) enemy.SetActive(false);
            yield break;
        }

        if (resultText != null) resultText.text = reviewFeedback ?? $"敵の攻撃！ {damage}ダメージ";
        QueueNextRound(reviewFeedback != null ? Mathf.Max(nextRoundDelay,reviewErrorDisplaySeconds) : -1);
    }

    private void QueueNextRound(float delay = -1)
    {
        if (gameComplete) return;
        StopNextRoundCoroutine();
        nextRoundCoroutine = StartCoroutine(StartNextRoundAfterDelay(delay));
    }

    private IEnumerator StartNextRoundAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay >= 0 ? delay : nextRoundDelay);
        nextRoundCoroutine = null;
        StartRound();
    }

    private void StopNextRoundCoroutine()
    {
        if (nextRoundCoroutine == null) return;
        StopCoroutine(nextRoundCoroutine);
        nextRoundCoroutine = null;
    }

    private void StopEnemyMovement()
    {
        if (enemy == null) return;
        EnemyMove enemyMove = enemy.GetComponent<EnemyMove>();
        if (enemyMove != null) enemyMove.StopMove();
    }

    private void SetInput(string value)
    {
        if (answerInput == null) return;
        isFilteringInput = true;
        answerInput.SetTextWithoutNotify(value);
        answerInput.caretPosition = value.Length;
        isFilteringInput = false;
    }

    private void UpdateCharge()
    {
        if (string.IsNullOrEmpty(currentWord)) { if (chargeText != null) chargeText.text = string.Empty; return; }
        if (bossEncounterActive)
        {
            if (chargeText != null) chargeText.text = BossProgressText();
            // Neither magic size nor text exposes spelling length or correct prefixes before submission.
            if (playerAttack != null && !isCasting) playerAttack.SetCharge(0f);
            return;
        }
        int typedCount = 0;
        string input = answerInput != null ? answerInput.text : string.Empty;
        while (typedCount < input.Length && typedCount < currentWord.Length &&
            char.ToLowerInvariant(input[typedCount]) == currentWord[typedCount]) typedCount++;
        if (chargeText != null)
        {
            chargeText.richText = true;
            chargeText.text = "<color=#65DD8A>" + new string('■',typedCount) + "</color><color=#A5A0AE>" + new string('□',currentWord.Length-typedCount) + "</color>";
        }
        HighlightLearningWord(typedCount);
        UpdateNormalLearningProgress();
        if (playerAttack != null) playerAttack.SetCharge((float)typedCount / currentWord.Length);
    }

    private string NormalWordKey(string spelling)
    {
        string id = CompatibleWordId(selectedMapIndex,spelling);
        return !string.IsNullOrWhiteSpace(id) ? "id:"+id : "english:"+NormalizeAnswer(spelling);
    }

    private bool NormalLearningGoalsMet => normalAvailableWordCount > 0 &&
        defeatedNormalEnemyCount >= Mathf.Max(1,normalKillGoal) && normalRunWords.Count >= normalActualWordGoal;

    private void UpdateNormalLearningProgress()
    {
        if (bossEncounterActive || modeText == null) return;
        modeText.fontSize = 20; modeText.rectTransform.sizeDelta = new Vector2(1200,80);
        modeText.rectTransform.anchoredPosition = wordText.rectTransform.anchoredPosition+new Vector2(0,110);
        modeText.text = $"LEARNING MODE（学習モード）\n討伐数：{defeatedNormalEnemyCount} / {Mathf.Max(1,normalKillGoal)}\n学習単語：{normalRunWords.Count} / {normalActualWordGoal}";
    }

    private void HighlightLearningWord(int typedCount)
    {
        if (bossEncounterActive || wordText == null || string.IsNullOrEmpty(currentWord)) return;
        typedCount = Mathf.Clamp(typedCount,0,currentWord.Length);
        var entry = DefinitionFor(selectedMapIndex,currentWord);
        string highlighted = "<color=#65DD8A>"+currentWord.Substring(0,typedCount)+"</color>"+currentWord.Substring(typedCount);
        wordText.richText = true;
        wordText.text = $"<size=32>{highlighted}</size>\n<size=24>{(!string.IsNullOrWhiteSpace(entry?.japaneseMeaning)?entry.japaneseMeaning:"日本語訳が未設定です。")}</size>"+
            (!string.IsNullOrWhiteSpace(entry?.phonetic)?$"\n<size=20>{entry.phonetic}</size>":string.Empty);
    }

    private void FinishNormalLearning(bool unavailable = false)
    {
        if (bossEncounterActive || gameComplete || (!unavailable && !NormalLearningGoalsMet)) return;
        gameComplete = true; // Guard before cancellation/UI callbacks.
        if(!unavailable)RewardLearningCompletionGold();
        CancelBattle();
        if (enemy != null) enemy.SetActive(false);
        if (wordText != null) wordText.text = string.Empty;
        if (timerText != null) timerText.text = string.Empty;
        if (chargeText != null) chargeText.text = string.Empty;
        if (resultText != null) resultText.text = unavailable ? "学習単語が設定されていません。" : "学習完了！";
        var music = FindAnyObjectByType<MusicBeatManager>(); if (music != null) music.StopMusicGame();
        if (resultUI == null) return;
        EnsureResultPanel();
        foreach (string name in new[] { "RetryButton", "MainMenuButton" })
        {
            Transform legacy = resultUI.transform.Find(name); if (legacy != null) legacy.gameObject.SetActive(false);
        }
        int attempts = normalCompletedQuestions+normalTimedOutQuestions;
        float accuracy = attempts > 0 ? 100f*normalCleanAnswers/attempts : 0f;
        long coins = System.Math.Max(0L,(gachaSystem != null ? gachaSystem.Coins : runStartCoins)-runStartCoins);
        if (resultSummaryText != null) resultSummaryText.text = unavailable ? "学習単語が設定されていません。\nマップの単語設定を確認してください。" :
            $"<color=#FFD45A>学習完了！</color>\n\n討伐数：{defeatedNormalEnemyCount}\n異なる学習単語：{normalRunWords.Count}\n正確率（誤入力なし）：{accuracy:0.#}%\n獲得コイン：+{coins}";
        EnsureLearningReturnButton();
        resultUI.SetActive(true);
        learningReturnButton.gameObject.SetActive(true);
    }

    private void EnsureLearningReturnButton()
    {
        if (learningReturnButton != null) return;
        var go = new GameObject("LearningReturnButton",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
        go.layer = resultUI.layer; go.transform.SetParent(resultUI.transform,false);
        var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
        rect.sizeDelta = new Vector2(340,54); rect.anchoredPosition = new Vector2(0,-130);
        go.GetComponent<Image>().color = new Color(.17f,.11f,.25f,1);
        var border = go.AddComponent<Outline>(); border.effectColor = new Color(.55f,.42f,.68f); border.effectDistance = new Vector2(2,-2);
        learningReturnButton = go.GetComponent<Button>(); learningReturnButton.onClick.AddListener(ReturnToMapSelection);
        var text = new GameObject("Label",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
        text.layer = go.layer; text.transform.SetParent(go.transform,false);
        var textRect = text.GetComponent<RectTransform>(); textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8,4); textRect.offsetMax = new Vector2(-8,-4);
        var label = text.GetComponent<TextMeshProUGUI>(); OpeningManager.SupportJapanese(label);
        label.text = "戻る"; label.fontSize = 26; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
    }

    private void UpdateTimer()
    {
        if (timerText != null) timerText.text = isRoundActive && !bossReviewOnly ? Mathf.CeilToInt(timeLeft).ToString() : string.Empty;
    }

    private static string NormalizeAnswer(string value) => (value ?? string.Empty).Trim().ToLowerInvariant();

    private WordDefinition DefinitionFor(int mapIndex,string spelling)
    {
        if(bossEncounterActive && activeBossReviewDefinition!=null && NormalizeAnswer(activeBossReviewDefinition.english)==NormalizeAnswer(spelling))return activeBossReviewDefinition;
        EnsureDefaultMaps();
        if (mapIndex < 0 || mapIndex >= maps.Count) return null;
        foreach (var entry in StageVocabulary(mapIndex))
            if (entry != null && NormalizeAnswer(entry.english) == NormalizeAnswer(spelling)) return entry;
        return null;
    }

    private WordProgress FindRecord(int mapIndex,string spelling)
    {
        EnsureProgressIndex();
        string id = CompatibleWordId(mapIndex,spelling);
        if (!string.IsNullOrWhiteSpace(id))
            return progressByIdentity.TryGetValue(ProgressKey(id,LearningLanguage.English),out var known) ? known : null;
        foreach (var record in learningHistory.records)
        {
            if (record == null || record.language != LearningLanguage.English || record.mapIndex != mapIndex || NormalizeAnswer(record.word) != NormalizeAnswer(spelling)) continue;
            // Only unresolved legacy rows use spelling/map fallback; known IDs are never guessed across senses.
            if (!string.IsNullOrWhiteSpace(record.wordId)) continue;
            RefreshMastery(record);
            return record;
        }
        return null;
    }

    private List<string> UniqueMapWords(int mapIndex)
    {
        var result = new List<string>();
        var unique = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (string spelling in MapWords(mapIndex))
        {
            string word = NormalizeAnswer(spelling);
            if (word.Length > 0 && unique.Add(word)) result.Add(word);
        }
        return result;
    }

    private string[] ReviewableMapWords(int mapIndex)
    {
        var review = new List<string>();
        foreach (string word in LearnedMapWords(mapIndex))
        {
            var entry = DefinitionFor(mapIndex,word);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.japaneseMeaning)) review.Add(word);
        }
        return review.ToArray();
    }

    private string SelectQuestion(string[] pool)
    {
        if (bossEncounterActive)
        {
            if(BossState==WordRpg.Combat.BossBattleState.CORRECTION)
                return NextCorrectionWord();
            return bossQuestionQueue.Count > 0 ? ActivateBossReviewWord(bossQuestionQueue.Dequeue()) : string.Empty;
        }
        return SelectNormalLearningQuestion();
    }

    private void RequeueReviewWord(string word)
    {
        if (!bossEncounterActive || string.IsNullOrEmpty(word)) return;
        bossCorrections[NormalWordKey(word)] = activeBossReviewDefinition?.wordId ?? string.Empty;
    }

    private void SubmitReviewAnswer(string rawInput)
    {
        if (!bossEncounterActive || !isRoundActive || isCasting || reviewAnswerRevealed || IsGameOver() || gameComplete || Time.timeScale <= 0f) return;
        string submitted = NormalizeAnswer(rawInput);
        bool correct = submitted == NormalizeAnswer(currentWord);
        var entry = DefinitionFor(selectedMapIndex,currentWord);
        if (!correct && submitted.Length > 0 && entry?.acceptedAnswers != null)
            foreach (string accepted in entry.acceptedAnswers)
                if (!string.IsNullOrWhiteSpace(accepted) && submitted == NormalizeAnswer(accepted)) { correct = true; break; }
        if(BossState==WordRpg.Combat.BossBattleState.CORRECTION)
        { HandleCorrectionAnswer(correct); return; }
        if(!bossOfficialAttempted.Add(NormalWordKey(currentWord))) return;
        if (correct) { bossInitialCorrect++; CompleteWord(); return; }
        var record = GetOrCreateRecord(currentWord);
        if (record != null) { RecordIndependentResult(record,false); SaveLearningHistory(); }
        incorrectInputCount++;
        RequeueReviewWord(currentWord);
        reviewAnswerRevealed = true;
        if (answerInput != null) answerInput.readOnly = true;
        if (playerAttack != null) playerAttack.SetCharge(0f);
        if (resultText != null) resultText.text = $"不正解\n正解：{currentWord} ― {entry?.japaneseMeaning}";
        UpdateCharge(); // Refresh live accuracy immediately after this first wrong answer.
        // Enemy approach is intentionally untouched while feedback is visible.
        reviewFeedbackRoutine = StartCoroutine(NextReviewAfterFeedback(runGeneration,questionGeneration));
    }

    private IEnumerator NextReviewAfterFeedback(int run,int question)
    {
        yield return new WaitForSeconds(Mathf.Max(.5f,reviewErrorDisplaySeconds));
        reviewFeedbackRoutine = null;
        if (run != runGeneration || question != questionGeneration || !isRoundActive || isCasting || IsGameOver() || gameComplete) yield break;
        var mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (!bossReviewOnly && mover != null && mover.RemainingApproachTime <= 0f) yield break;
        reviewAnswerRevealed = false;
        if(!PrepareNextBossPhase())yield break;
        currentWord = SelectQuestion(bossReviewPool);
        mistakesForCurrentWord = 0;
        SetInput(string.Empty);
        PresentQuestion();
        if (resultText != null) resultText.text = bossReviewOnly ? "残りの復習を完了してください。" : string.Empty;
        UpdateCharge();
        FocusAnswerInput();
    }

    private void StopReviewFeedback()
    {
        if (reviewFeedbackRoutine != null) StopCoroutine(reviewFeedbackRoutine);
        reviewFeedbackRoutine = null;
        reviewAnswerRevealed = false;
    }

    private void EnsureStudyUI()
    {
        if (studyUIReady || wordText == null || answerInput == null) return;
        studyUIReady = true;
        var inputRect = answerInput.GetComponent<RectTransform>();
        originalInputPosition = inputRect.anchoredPosition; originalInputSize = inputRect.sizeDelta;
        originalInputAnchorMin = inputRect.anchorMin; originalInputAnchorMax = inputRect.anchorMax;
        var background = answerInput.GetComponent<Image>(); if (background != null) originalInputColor = background.color;
        var header = new GameObject("StudyModeLabel",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
        header.layer = wordText.gameObject.layer; header.transform.SetParent(wordText.transform.parent,false);
        var rect = header.GetComponent<RectTransform>(); rect.anchorMin = wordText.rectTransform.anchorMin; rect.anchorMax = wordText.rectTransform.anchorMax;
        rect.anchoredPosition = wordText.rectTransform.anchoredPosition+new Vector2(0,95); rect.sizeDelta = new Vector2(1200,38);
        modeText = header.GetComponent<TextMeshProUGUI>(); OpeningManager.SupportJapanese(modeText);
        modeText.fontSize = 24; modeText.alignment = TextAlignmentOptions.Center; modeText.raycastTarget = false;
        OpeningManager.SupportJapanese(wordText); wordText.enableAutoSizing = true; wordText.fontSizeMin = 18; wordText.fontSizeMax = 32;
        if (chargeText != null)
        {
            OpeningManager.SupportJapanese(chargeText); chargeText.fontSize = 22;
            chargeText.rectTransform.anchoredPosition = wordText.rectTransform.anchoredPosition+new Vector2(0,-85);
        }
    }

    private void ConfigureStudyInput()
    {
        EnsureStudyUI();
        if (!studyUIReady) return;
        modeText.gameObject.SetActive(true);
        modeText.text = bossEncounterActive ? "REVIEW MODE（復習モード）" : "LEARNING MODE（学習モード）";
        if(chargeText!=null)
        {
            if(!chargeLayoutCaptured){ordinaryChargeSize=chargeText.rectTransform.sizeDelta;chargeLayoutCaptured=true;}
            chargeText.rectTransform.sizeDelta=bossEncounterActive?new Vector2(1180,86):ordinaryChargeSize;
            chargeText.fontSize=bossEncounterActive?20:22;
            chargeText.richText=true;
        }
        if (bossEncounterActive)
        {
            modeText.fontSize = 24; modeText.rectTransform.sizeDelta = new Vector2(1200,38);
            modeText.rectTransform.anchoredPosition = wordText.rectTransform.anchoredPosition+new Vector2(0,95);
        }
        else UpdateNormalLearningProgress();
        answerInput.characterValidation = TMP_InputField.CharacterValidation.None;
        answerInput.inputValidator = null;
        answerInput.lineType = TMP_InputField.LineType.SingleLine;
        answerInput.characterLimit = 0;
        answerInput.richText = false;
        if (OpeningManager.ReadableUIFont != null) answerInput.fontAsset = OpeningManager.ReadableUIFont;
        answerInput.pointSize = 26;
        var inputRect = answerInput.GetComponent<RectTransform>();
        var background = answerInput.GetComponent<Image>();
        if (bossEncounterActive)
        {
            inputRect.anchorMin = inputRect.anchorMax = new Vector2(.5f,.5f);
            inputRect.anchoredPosition = wordText.rectTransform.anchoredPosition+new Vector2(0,-155);
            inputRect.sizeDelta = new Vector2(640,52);
            if (background != null) background.color = new Color(.10f,.07f,.17f,.95f);
        }
        else
        {
            inputRect.anchorMin = originalInputAnchorMin; inputRect.anchorMax = originalInputAnchorMax;
            inputRect.anchoredPosition = originalInputPosition; inputRect.sizeDelta = originalInputSize;
            if (background != null) background.color = originalInputColor;
        }
        if (answerInput.textComponent != null)
        {
            OpeningManager.SupportJapanese(answerInput.textComponent);
            answerInput.textComponent.richText = false; answerInput.textComponent.color = Color.white;
            answerInput.textComponent.fontSize = 26; answerInput.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
        }
        if (answerInput.placeholder is TMP_Text hint)
        {
            OpeningManager.SupportJapanese(hint);
            hint.text = bossEncounterActive ? "英単語を入力して Enter" : string.Empty;
        }
    }

    private void PresentQuestion()
    {
        questionGeneration++;
        var entry = DefinitionFor(selectedMapIndex,currentWord);
        if (wordText != null)
        {
            wordText.richText = !bossEncounterActive;
            wordText.text = bossEncounterActive ? entry?.japaneseMeaning ?? "日本語訳が未設定です。" :
                $"<size=32>{currentWord}</size>\n<size=24>{(!string.IsNullOrWhiteSpace(entry?.japaneseMeaning)?entry.japaneseMeaning:"日本語訳が未設定です。")}</size>"+
                (!string.IsNullOrWhiteSpace(entry?.phonetic)?$"\n<size=20>{entry.phonetic}</size>":string.Empty);
        }
        if (bossEncounterActive)
        {
            if (pronunciationSource != null) pronunciationSource.Stop();
        }
        else
        {
            var record = GetOrCreateRecord(currentWord);
            if (record != null) { TouchNormalStudy(record); record.learningCount++; SaveLearningHistory(); }
            PlayLearningPronunciation(entry);
        }
    }

    private void PlayLearningPronunciation(WordDefinition entry)
    {
        if (pronunciationSource != null) pronunciationSource.Stop();
        if (bossEncounterActive || entry == null || entry.pronunciation == null) return;
        if (pronunciationSource == null)
        {
            var sound = new GameObject("Learning Pronunciation"); sound.transform.SetParent(transform,false);
            pronunciationSource = sound.AddComponent<AudioSource>(); pronunciationSource.playOnAwake = false;
            pronunciationSource.spatialBlend = 0; ownsPronunciationSource = true;
        }
        if (ownsPronunciationSource && audioSource != null)
        {
            pronunciationSource.volume = audioSource.volume; pronunciationSource.mute = audioSource.mute;
            pronunciationSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
        }
        pronunciationSource.clip = entry.pronunciation; pronunciationSource.loop = false; pronunciationSource.Play();
    }

    private void OnDestroy()
    {
        if (modeText != null) Destroy(modeText.gameObject);
        if (learningReturnButton != null) Destroy(learningReturnButton.gameObject);
    }

    private int CurrentMaxHP => BattleStats.MaxHP;
    private void UpdateHpText() { if (hpText != null) hpText.text = $"HP {hp}/{CurrentMaxHP}"; }
    private void UpdateScoreText() { if (scoreText != null) scoreText.text = $"SCORE : {score}"; }

    public void FocusAnswerInput()
    {
        if (focusRoutine == null && isActiveAndEnabled && isRoundActive && !isCasting &&
            !IsGameOver() && !gameComplete && Time.timeScale > 0f)
            focusRoutine = StartCoroutine(FocusNextFrame());
    }

    private IEnumerator FocusNextFrame()
    {
        yield return null;
        focusRoutine = null;
        if (answerInput == null || !answerInput.isActiveAndEnabled || !isRoundActive ||
            isCasting || IsGameOver() || gameComplete || Time.timeScale == 0f) yield break;
        answerInput.readOnly = false;
        if (!answerInput.isFocused)
        {
            answerInput.Select();
            answerInput.ActivateInputField();
        }
    }

    private void CancelBattle()
    {
        if(bossEncounterActive && !bossResultSettled && lockedBoss != null) SettleBossResult(false);
        battleStatsLocked = false;
        runGeneration++;
        questionGeneration++;
        StopAllCoroutines();
        bossPendingAttackTickets.Clear();bossSettlementWait=null;
        reviewFeedbackRoutine = null;
        reviewAnswerRevealed = false;
        if (pronunciationSource != null) pronunciationSource.Stop();
        focusRoutine = null;
        nextRoundCoroutine = null;
        isRoundActive = false;
        isCasting = false;
        if (playerAttack != null) playerAttack.CancelCombat();
        EnemyMove mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (mover != null) mover.ReturnToStart();
        if (answerInput != null) answerInput.readOnly = true;
    }

    public void ResetGame()
    {
        LoadLearningHistory();
        battlePrepared = true;
        bossRequestedOnStart = false;
        CancelBattle();
        RestoreBattleUIAfterResult();
        activeBossReviewDefinition=null;
        nextRoundCoroutine = null;
        isRoundActive = false;
        isCasting = false;
        score = 0;
        incorrectInputCount = 0;
        currentIndex = -1;
        currentWord = string.Empty;
        enemyHp = 0;
        defeatedNormalEnemyCount = 0;
        normalRunWords.Clear(); normalEnemyWords.Clear();
        normalLearningQueue.Clear(); reviewChallengeId = null;
        vocabularyIds.Clear(); vocabularyById = null; progressIndexReady = false;
        normalCompletedQuestions = normalCleanAnswers = normalTimedOutQuestions = 0;
        var availableKeys = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (string spelling in UniqueMapWords(selectedMapIndex)) availableKeys.Add(NormalWordKey(spelling));
        normalAvailableWordCount = availableKeys.Count;
        normalActualWordGoal = Mathf.Min(Mathf.Max(1,normalDistinctWordGoal),normalAvailableWordCount);
        normalActualEnemyWordGoal = Mathf.Min(1,normalAvailableWordCount);
        BuildNormalLearningQueue();
        bossWordIndex = -1;
        activeEnemyProfile = null;
        bossEncounterActive = false;
        bossReviewOnly = false;
        bossFinalizing = false;
        lockedBoss=null;bossResultSettled=true;bossOfficialAttempted.Clear();bossCorrections.Clear();LastBossResult=null;
        bossReviewPool = new string[0];
        activeBossReviewDefinition=null;bossReviewDefinitions.Clear();
        bossQuestionQueue.Clear();
        bossReviewedWords.Clear();
        requiredBossReviews = 0;
        ApplyEnemyAppearance();
        gameComplete = false;
        unlockedNextMapThisRun = false;
        LockPlayerBattleStats();
        appliedMaxHP = CurrentMaxHP;
        hp = appliedMaxHP;
        BeginEconomicSession();
        runStartCoins = gachaSystem != null ? gachaSystem.Coins : 0;

        if (resultUI != null) resultUI.SetActive(false);
        if (learningReturnButton != null) learningReturnButton.gameObject.SetActive(false);
        if (enemy != null) enemy.SetActive(false);
        if (wordText != null) wordText.text = string.Empty;
        if (resultText != null) resultText.text = string.Empty;
        if (timerText != null) timerText.text = string.Empty;
        SetInput(string.Empty);
        UpdateCharge();
        if (playerAttack != null) playerAttack.SetCharge(0f);
        UpdateHpText();
        UpdateScoreText();
        EnsureStudyUI();
        ConfigureStudyInput();
    }

    // Kept so existing scene references remain valid; battles no longer have a song time limit.
    public void FinishGame() { }
    public void ForceMissIfRunning() => EnemyAttack();

    private void HandleEquipmentChanged(GachaSystem.Equipment equipment)
    {
        if(battleStatsLocked)return;
        int newMaxHp = CurrentMaxHP;
        bool alreadyDefeated = appliedMaxHP > 0 && hp <= 0;
        hp = alreadyDefeated ? 0 : Mathf.Clamp(hp + newMaxHp - appliedMaxHP, 0, newMaxHp);
        appliedMaxHP = newMaxHp;
        UpdateHpText();
        if (hp <= 0 && (isRoundActive || isCasting)) ShowBattleResult(false);
    }

    private double ActiveEnemyMaxHP => bossEncounterActive && lockedBoss != null ? lockedBoss.maxHP : StageNormalValue(Balance.normalHP);
    private double ActiveEnemyAttackDamage => bossEncounterActive && lockedBoss != null ? lockedBoss.attack : StageNormalValue(Balance.normalATK);
    private double ActiveEnemyDefense => bossEncounterActive && lockedBoss != null ? lockedBoss.defense : StageNormalValue(Balance.normalDEF);
    private float ActiveEnemyApproachTime => activeEnemyProfile != null ? activeEnemyProfile.approachTime : enemyApproachTime;
    private string ActiveEnemyName => activeEnemyProfile != null && !string.IsNullOrWhiteSpace(activeEnemyProfile.displayName)
        ? activeEnemyProfile.displayName : (bossEncounterActive ? "Boss" : "Enemy");

    private void SelectEnemyProfile()
    {
        activeEnemyProfile = null;
        MapDefinition map = CurrentMap;
        // No kill-count transition: only RequestBossChallenge enters a Boss encounter.
        if (map != null)
        {
            activeEnemyProfile = bossEncounterActive ? map.bossEnemy : map.normalEnemy;
            if (bossEncounterActive && activeEnemyProfile != null)
            {
                activeEnemyProfile = JsonUtility.FromJson<EnemyProfile>(JsonUtility.ToJson(activeEnemyProfile));
                if (IsFirstMapBossStage) activeEnemyProfile.displayName = firstMapBossName;
            }
            ApplyEnemyAppearance();
            return;
        }
        if (enemyProfiles == null || enemyProfiles.Count == 0) return;

        if (bossEncounterActive)
        {
            foreach (EnemyProfile profile in enemyProfiles)
            {
                if (profile != null && profile.isBoss)
                {
                    activeEnemyProfile = profile;
                    return;
                }
            }
            return;
        }

        int normalProfileCount = 0;
        foreach (EnemyProfile profile in enemyProfiles)
            if (profile != null && !profile.isBoss) normalProfileCount++;
        if (normalProfileCount == 0) return;

        int targetIndex = cycleEnemyProfiles ? defeatedNormalEnemyCount % normalProfileCount : 0;
        int currentIndex = 0;
        foreach (EnemyProfile profile in enemyProfiles)
        {
            if (profile == null || profile.isBoss) continue;
            if (currentIndex++ != targetIndex) continue;
            activeEnemyProfile = profile;
            return;
        }
    }

    private string[] GetActiveWordPool()
    {
        if (!bossEncounterActive) return ActiveBaseWords;
        return bossReviewPool;
    }

    private string[] LearnedMapWords(int mapIndex)
    {
        LoadLearningHistory();
        var result = new List<string>();
        var ids = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (string word in UniqueMapWords(mapIndex))
        {
            var record = FindRecord(mapIndex,word);
            if (record == null || record.masteryState == MasteryState.Unlearned) continue;
            string id = CompatibleWordId(mapIndex,word);
            if (ids.Add(string.IsNullOrWhiteSpace(id)?"english:"+word:"id:"+id)) result.Add(word);
        }
        result.Sort((a,b)=>ReviewWeight(FindRecord(mapIndex,b)).CompareTo(ReviewWeight(FindRecord(mapIndex,a))));
        return result.ToArray();
    }

    public void RequestBossChallenge()
    {
        if (!isActiveAndEnabled || bossEncounterActive || IsGameOver() || gameComplete || Time.timeScale <= 0f) return;
        BuildBossReviewCandidates();
        string[] review = new List<string>(bossReviewDefinitions.Keys).ToArray();
        if (!IsBossChallengeUnlocked(selectedMapIndex) || review.Length == 0)
        {
            ReturnToMapSelection();
            return;
        }
        CancelBattle();
        if (enemy != null) enemy.SetActive(false);
        bossEncounterActive = true;
        bossWasClearedAtStart=BossProgression.GetStageState(CurrentMap.stageId,LearningLanguage.English)?.bossCleared==true;
        reviewChallengeId = System.Guid.NewGuid().ToString("N");
        bossReviewOnly = false;
        LockPlayerBattleStats();
        var chosen = new List<string>(review);
        chosen.Sort(CompareOfficialReviewPriority);
        if(chosen.Count > System.Math.Max(1,Balance.ReviewTarget(CurrentMap)))chosen.RemoveRange(System.Math.Max(1,Balance.ReviewTarget(CurrentMap)),chosen.Count-System.Math.Max(1,Balance.ReviewTarget(CurrentMap)));
        bossReviewPool=chosen.ToArray();
        bossQuestionQueue.Clear();
        foreach (string word in bossReviewPool) bossQuestionQueue.Enqueue(word);
        bossReviewedWords.Clear();bossOfficialAttempted.Clear();bossCorrections.Clear();
        requiredBossReviews=bossReviewPool.Length;
        bossEffectiveDamage=0;bossInitialCorrect=0;bossResultSettled=false;LastBossResult=null;
        BossState=WordRpg.Combat.BossBattleState.NORMAL;
        if(!WordRpg.Combat.BossAttributeStore.TryGetOrLock(CurrentMap,LearningLanguage.English,requiredBossReviews,BattleStats,gachaSystem,Balance,HasLegacyBossAttemptEvidence(),out lockedBoss))
        {
            bossEncounterActive=false;
            if(resultText!=null)resultText.text="ボス属性を保存できませんでした。";
            ReturnToMapSelection();return;
        }
        bossWordIndex = -1;
        enemyHp = 0;
        currentWord = string.Empty;
        if (bossGrowth.restorePlayerHPOnChallenge) { hp = CurrentMaxHP; appliedMaxHP = hp; UpdateHpText(); }
        StartRound();
    }

    private bool IsFirstMapBossStage => !string.IsNullOrWhiteSpace(firstMapBossStageId) ? CurrentMap?.stageId == firstMapBossStageId : selectedMapIndex == 0;

    private void ApplyEnemyAppearance()
    {
        var mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (mover != null) mover.SetAppearance(bossEncounterActive && IsFirstMapBossStage ? firstMapBossSprite : null, firstMapBossScale);
    }

    public bool QueueBossChallenge()
    {
        if (!IsBossChallengeUnlocked(selectedMapIndex) || !HasBossReviewCandidates()) return false;
        bossRequestedOnStart = true;
        return true;
    }

    private IEnumerable<WordDefinition> StageVocabulary(int mapIndex)
    {
        EnsureDefaultMaps();
        if (mapIndex < 0 || mapIndex >= maps.Count || maps[mapIndex] == null) yield break;
        var map = maps[mapIndex];
        if (map.wordIds != null && map.wordIds.Count > 0)
        {
            if (vocabularyById == null)
            {
                vocabularyById = new Dictionary<string,WordDefinition>(System.StringComparer.Ordinal);
                foreach (var stage in maps)
                    if (stage?.vocabulary != null) foreach (var definition in stage.vocabulary)
                        if (definition != null && !string.IsNullOrWhiteSpace(definition.wordId) && !vocabularyById.ContainsKey(definition.wordId)) vocabularyById.Add(definition.wordId,definition);
            }
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (string id in map.wordIds)
                if (!string.IsNullOrWhiteSpace(id) && seen.Add(id) && vocabularyById.TryGetValue(id,out var definition)) yield return definition;
            yield break;
        }
        if (map.vocabulary != null) foreach (var definition in map.vocabulary) if (definition != null) yield return definition;
    }

    private string[] MapWords(int mapIndex)
    {
        EnsureDefaultMaps();
        if (mapIndex < 0 || mapIndex >= maps.Count || maps[mapIndex] == null) return new string[0];
        var map = maps[mapIndex];
        if (map.wordIds != null && map.wordIds.Count > 0)
        {
            var linked = new List<string>();
            foreach (var definition in StageVocabulary(mapIndex)) if (!string.IsNullOrWhiteSpace(definition.english)) linked.Add(definition.english);
            return linked.ToArray();
        }
        return map.words != null && map.words.Length > 0 ? map.words : words ?? new string[0];
    }

    private int NormalLearningGoal(int mapIndex)
    {
        var unique = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (var spelling in MapWords(mapIndex))
        {
            if (string.IsNullOrWhiteSpace(spelling)) continue;
            string id = CompatibleWordId(mapIndex,spelling);
            unique.Add(string.IsNullOrWhiteSpace(id)?"english:"+NormalizeAnswer(spelling):"id:"+id);
        }
        return unique.Count > 0 ? Mathf.Clamp(Mathf.CeilToInt(unique.Count*Mathf.Clamp01(bossGrowth.bossUnlockLearningRatio)),1,unique.Count) : 0;
    }

    private void UpdateNormalCompletion(int mapIndex)
    {
        EnsureMapProgressLoaded();
        if (!IsMapUnlocked(mapIndex)) return;
        var existing = BossProgression.GetStageState(maps[mapIndex].stageId,LearningLanguage.English);
        if (existing?.bossEligible == true) return;
        int goal = NormalLearningGoal(mapIndex);
        if (goal > 0 && LearnedMapWords(mapIndex).Length >= goal)
            if (BossProgression.CompleteStageLearning(maps[mapIndex].stageId,LearningLanguage.English) && mapIndex == selectedMapIndex) bossUnlockNotice = true;
    }

    public bool IsNormalLearningComplete(int mapIndex)
    {
        UpdateNormalCompletion(mapIndex);
        return mapIndex >= 0 && mapIndex < MapCount && BossProgression.GetStageState(maps[mapIndex].stageId,LearningLanguage.English)?.normalComplete == true;
    }

    public bool IsBossChallengeUnlocked(int mapIndex)
    {
        UpdateNormalCompletion(mapIndex);
        return IsMapUnlocked(mapIndex) && BossProgression.GetStageState(maps[mapIndex].stageId,LearningLanguage.English)?.bossEligible == true;
    }

    public bool IsMapBossComplete(int mapIndex)
    {
        EnsureMapProgressLoaded();
        return mapIndex >= 0 && mapIndex < MapCount && BossProgression.GetStageState(maps[mapIndex].stageId,LearningLanguage.English)?.bossCleared == true;
    }

    public string GetBossUnlockHint(int mapIndex)
    {
        if (!IsMapUnlocked(mapIndex)) return "前のマップのBOSSを倒すと解放されます。";
        if (IsBossChallengeUnlocked(mapIndex) && ReviewableMapWords(mapIndex).Length == 0) return "復習用の日本語訳を設定してください。";
        if (IsMapBossComplete(mapIndex)) return "BOSSクリア済み・通常戦闘とBOSS戦は再挑戦できます。";
        if (IsBossChallengeUnlocked(mapIndex)) return ReviewableMapWords(mapIndex).Length>0 ? "通常学習クリア・BOSS戦に挑戦できます。" : "復習用の日本語訳を設定してください。";
        return $"学習済み {LearnedMapWords(mapIndex).Length}/{NormalLearningGoal(mapIndex)}語でBOSS戦を解放";
    }

    private void ReturnToMapSelection()
    {
        CancelBattle();
        var menu = FindAnyObjectByType<OpeningManager>();
        if (menu != null) menu.ReturnToMapSelection();
    }

    private IEnumerator ReturnToMapSelectionAfterBossFailure()
    {
        yield return new WaitForSeconds(Mathf.Max(0,bossGrowth.failureReturnDelay));
        ReturnToMapSelection();
    }

    private void FinishBossVictory()
    {
        if (!bossEncounterActive || bossFinalizing || gameComplete || !BossVictoryConditions) return;
        bossFinalizing = true; bossReviewOnly = true; isRoundActive = false;
        StopNextRoundCoroutine(); StopReviewFeedback();
        if (answerInput != null) answerInput.readOnly = true;
        StartCoroutine(FinalizeBossVictory());
    }

    private IEnumerator FinalizeBossVictory()
    {
        while (playerAttack != null && playerAttack.IsCasting) yield return null;
        isCasting = false;
        EnemyMove mover = enemy != null ? enemy.GetComponent<EnemyMove>() : null;
        if (mover != null) yield return mover.PlayDefeatFeedback();
        else if (enemy != null) enemy.SetActive(false);
        // Same existing reward formula, issued once only after the review condition and death feedback.
        CommitBossVictory();
    }

    private void CommitBossVictory()
    {
        if (!bossEncounterActive || !BossVictoryConditions) return;
        var stats = BattleStats;
        int nextMap = NextStageIndex();
        EnsureMapProgressLoaded();
        bool nextWasUnlocked = nextMap >= 0 && IsMapUnlocked(nextMap);
        bool saved = BossProgression.RecordVictory(selectedMapIndex,nextMap,nextWasUnlocked,gachaSystem,stats,bossGrowth,CurrentMap.stageId,nextMap >= 0 ? maps[nextMap].stageId : null,maps,lockedPlayerEquipment);
        if (!saved)
        {
            if (resultText != null) resultText.text = "ボス進行データを保存できませんでした。既存データを確認してください。";
            CancelBattle();
            return;
        }
        gameComplete = true;
        isRoundActive = false;
        isCasting = false;
        if (answerInput != null) answerInput.readOnly = true;
        if (wordText != null) wordText.text = string.Empty;
        if (timerText != null) timerText.text = string.Empty;
        if (chargeText != null) chargeText.text = string.Empty;
        if (playerAttack != null) playerAttack.SetCharge(0f);
        unlockedNextMapThisRun = UnlockNextMap(nextMap,nextWasUnlocked);
        SettleBossResult(true);
        RewardBossEconomy();
        ShowBattleResult(true);
    }

    private void ShowBattleResult(bool victory)
    {
        bool bossFailure = bossEncounterActive && !victory;
        if(bossFailure) { SettleBossResult(false); gameComplete=true; }
        CancelBattle();
        if (answerInput != null) answerInput.readOnly = true;
        if (resultText != null) resultText.text = victory ? "ボスを倒した！" : "ゲームオーバー";
        MusicBeatManager musicManager = FindFirstObjectByType<MusicBeatManager>();
        if (musicManager != null) musicManager.StopMusicGame();
        if (resultUI == null)
        {
            if (bossFailure)
            {
                if(resultText!=null)resultText.text="ボス挑戦失敗\n"+(LastBossResult!=null?BossResultText(LastBossResult):string.Empty);
                StartCoroutine(ReturnToMapSelectionAfterBossFailure());
            }
            return;
        }

        EnsureResultPanel();
        if(bossEncounterActive) { HideBattleUIForResult(); LayoutBossResult(); }
        if (learningReturnButton != null) learningReturnButton.gameObject.SetActive(false);
        Transform originalBack = resultUI.transform.Find("MainMenuButton");
        if (originalBack != null) originalBack.gameObject.SetActive(true);
        Transform retry = resultUI.transform.Find("RetryButton");
        if (retry != null) retry.gameObject.SetActive(!bossFailure);
        int defeatedCount = defeatedNormalEnemyCount + (victory ? 1 : 0);
        long earnedCoins = System.Math.Max(0L, (gachaSystem != null ? gachaSystem.Coins : runStartCoins) - runStartCoins);
        if (resultSummaryText != null)
        {
            string title = victory ? "<color=#FFD45A>勝利！</color>" : "<color=#FF7070>ゲームオーバー</color>";
            string unlockMessage = unlockedNextMapThisRun ? "\n新しいマップが解放された！" : string.Empty;
            resultSummaryText.text = $"{title}\n\nスコア  {score}\n討伐数  {defeatedCount}\nコイン  +{earnedCoins}{unlockMessage}";
        }
        if(bossEncounterActive && LastBossResult!=null && resultSummaryText!=null) resultSummaryText.text = (victory?"<color=#FFD45A>勝利！</color>":"ボス挑戦失敗")+"\n"+BossResultText(LastBossResult)+$"\nコイン：+{earnedCoins}";
        resultUI.SetActive(true);
        if (bossFailure)
        {
            if (resultSummaryText != null) resultSummaryText.text = "ボス挑戦失敗\n"+(LastBossResult!=null?BossResultText(LastBossResult):string.Empty);
            StartCoroutine(ReturnToMapSelectionAfterBossFailure());
        }
    }

    private void EnsureResultPanel()
    {
        RectTransform panel = resultUI.GetComponent<RectTransform>();
        if (panel == null) return;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;

        Image backdrop = resultUI.GetComponent<Image>();
        if (backdrop == null) backdrop = resultUI.AddComponent<Image>();
        backdrop.color = new Color(0.025f, 0.035f, 0.07f, 0.9f);
        backdrop.raycastTarget = true;

        if (resultSummaryText == null)
        {
            GameObject summary = new GameObject("BattleSummary", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            summary.layer = resultUI.layer;
            summary.transform.SetParent(resultUI.transform, false);
            RectTransform summaryRect = summary.GetComponent<RectTransform>();
            summaryRect.anchorMin = new Vector2(0.5f, 0.5f);
            summaryRect.anchorMax = new Vector2(0.5f, 0.5f);
            summaryRect.sizeDelta = new Vector2(700f, 360f);
            summaryRect.anchoredPosition = new Vector2(0f, 130f);

            resultSummaryText = summary.GetComponent<TextMeshProUGUI>();
            if (resultText != null)
            {
                resultSummaryText.font = resultText.font;
                resultSummaryText.fontSharedMaterial = resultText.fontSharedMaterial;
            }
            else resultSummaryText.font = TMP_Settings.defaultFontAsset;
            OpeningManager.SupportJapanese(resultSummaryText);
            resultSummaryText.fontSize = 38f;
            resultSummaryText.alignment = TextAlignmentOptions.Center;
            resultSummaryText.color = Color.white;
        }

        if(!bossEncounterActive && resultSummaryText!=null)
        {
            var summaryRect=resultSummaryText.rectTransform;
            summaryRect.anchorMin=summaryRect.anchorMax=new Vector2(.5f,.5f);
            summaryRect.sizeDelta=new Vector2(700,360);summaryRect.anchoredPosition=new Vector2(0,130);
            resultSummaryText.enableAutoSizing=false;resultSummaryText.fontSize=38;resultSummaryText.alignment=TextAlignmentOptions.Center;
        }
        PositionResultButton("RetryButton", -100f);
        PositionResultButton("MainMenuButton", -165f);
    }

    private void PositionResultButton(string buttonName, float yPosition)
    {
        Transform button = resultUI.transform.Find(buttonName);
        if (button == null) return;
        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect == null) return;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, yPosition);
    }

    /// <summary>Returns the weakest words first for a later Boss review round.</summary>
    public string[] GetReviewWords(int maximumCount)
    {
        if (maximumCount <= 0 || learningHistory.records == null) return new string[0];
        List<WordProgress> ranked = new List<WordProgress>(learningHistory.records);
        ranked.Sort((left, right) => ReviewWeight(right).CompareTo(ReviewWeight(left)));

        List<string> result = new List<string>();
        foreach (WordProgress record in ranked)
        {
            if (record == null || record.language != LearningLanguage.English || string.IsNullOrEmpty(record.word) || ReviewWeight(record) <= 0) continue;
            result.Add(record.word);
            if (result.Count >= maximumCount) break;
        }
        return result.ToArray();
    }

    [ContextMenu("Clear Learning History")]
    public void ClearLearningHistory()
    {
        learningHistory = new WordProgressSave();
        progressIndexReady = false; progressByIdentity.Clear();
        if (saveLearningHistory) PlayerPrefs.DeleteKey(LearningHistoryKey);
    }

    private void RecordWordSuccess(string word, int mistakes)
    {
        WordProgress record = GetOrCreateRecord(word);
        if (record == null) return;
        if (bossEncounterActive) RecordIndependentResult(record,true);
        else
        {
            TouchNormalStudy(record); record.learningCorrectCount++;
            record.firstLearningAchieved = true; RefreshMastery(record);
            if(gachaSystem!=null && gachaSystem.RecordFirstWordEconomy(record.wordId))record.firstLearningRewardClaimed=true;
            string key = NormalWordKey(word);
            normalLearningQueue.RemoveAll(candidate=>NormalWordKey(candidate)==key);
        }
        SaveLearningHistory();
        if (!bossEncounterActive) UpdateNormalCompletion(selectedMapIndex);
    }

    private void RecordWordTimeout(string word, int mistakes)
    {
        WordProgress record = GetOrCreateRecord(word);
        if (record == null) return;
        if (bossEncounterActive)
        {
            if(BossState==WordRpg.Combat.BossBattleState.CORRECTION || !bossOfficialAttempted.Add(NormalWordKey(word)))return;
            RecordIndependentResult(record,false);
            record.bossReviewTimeoutCount++;record.bossTimeoutsIncludedInErrors++;
            record.lastReviewedAtUtc = NowUtc(); record.lastIndependentReviewResult = IndependentReviewResult.Timeout;
            InvalidateReviewStreak(record); RequeueReviewWord(word);
        }
        else { TouchNormalStudy(record); record.learningTimeoutCount++; normalTimedOutQuestions++; }
        SaveLearningHistory();
        if(bossEncounterActive)UpdateCharge(); // A timeout is one completed, incorrect first answer.
    }

    private string CompatibleWordId(int mapIndex,string spelling)
    {
        if(bossEncounterActive && activeBossReviewDefinition!=null && NormalizeAnswer(activeBossReviewDefinition.english)==NormalizeAnswer(spelling))return activeBossReviewDefinition.wordId;
        EnsureDefaultMaps();
        if (mapIndex < 0 || mapIndex >= maps.Count || maps[mapIndex] == null) return string.Empty;
        if (!vocabularyIds.TryGetValue(mapIndex,out var index))
        {
            index = new Dictionary<string,string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var entry in StageVocabulary(mapIndex))
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.english)) continue;
                string english = NormalizeAnswer(entry.english);
                if (index.TryGetValue(english,out string previous))
                {
                    if (previous != entry.wordId) index[english]=string.Empty;
                }
                else index[english]=entry.wordId ?? string.Empty;
            }
            vocabularyIds[mapIndex]=index;
        }
        return index.TryGetValue(NormalizeAnswer(spelling),out string id)?id:string.Empty;
    }

    private WordProgress GetOrCreateRecord(string word)
    {
        if (string.IsNullOrWhiteSpace(word)) return null;
        var existing = FindRecord(selectedMapIndex,word);
        if (existing != null) return existing;
        var record = new WordProgress { word=word,mapIndex=selectedMapIndex,wordId=CompatibleWordId(selectedMapIndex,word),language=LearningLanguage.English };
        learningHistory.records.Add(record);
        if (!string.IsNullOrWhiteSpace(record.wordId)) progressByIdentity[ProgressKey(record.wordId,record.language)]=record;
        return record;
    }

    private LearningPolicy ActiveLearningPolicy => learningPolicy ?? (learningPolicy = new LearningPolicy());
    private static long NowUtc() => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private static string ProgressKey(string wordId,LearningLanguage language) => ((int)language)+":"+wordId;

    private void EnsureProgressIndex()
    {
        LoadLearningHistory();
        if (progressIndexReady) return;
        progressByIdentity.Clear();
        if (learningHistory.records == null) learningHistory.records = new List<WordProgress>();
        foreach (var record in learningHistory.records)
        {
            if (record == null) continue;
            if (string.IsNullOrWhiteSpace(record.wordId)) record.wordId = CompatibleWordId(record.mapIndex,record.word);
            RefreshMastery(record);
            if (string.IsNullOrWhiteSpace(record.wordId)) continue;
            string key = ProgressKey(record.wordId,record.language);
            // Preserve every legacy row. Duplicate historical rows are not destructively compacted.
            if (!progressByIdentity.ContainsKey(key)) progressByIdentity.Add(key,record);
        }
        progressIndexReady = true;
    }

    private void RefreshMastery(WordProgress record)
    {
        if (record == null) return;
        bool learned = record.learningCorrectCount > 0 || record.correctCount > 0 || record.firstLearningAchieved;
        bool independentlyCorrect = record.bossReviewCorrectCount > 0 || record.firstIndependentReviewAchieved;
        if (learned) record.firstLearningAchieved = true;
        if (independentlyCorrect) record.firstIndependentReviewAchieved = true;
        // Old aggregate correct counts never become a consecutive review streak.
        if (record.consecutiveIndependentReviewCorrect >= Mathf.Max(1,ActiveLearningPolicy.masteryCorrectChallenges) ||
            (record.masteryState == MasteryState.Mastered && record.firstMasteryAchieved))
        { record.masteryState = MasteryState.Mastered; record.firstMasteryAchieved = true; }
        else record.masteryState = independentlyCorrect ? MasteryState.Reviewing : learned ? MasteryState.Learning : MasteryState.Unlearned;
    }

    private void TouchNormalStudy(WordProgress record)
    {
        long now = NowUtc();
        // Unknown historical first-learning times remain zero; do not fabricate an old date.
        bool hadHistory = record.learningCount>0 || record.learningCorrectCount>0 || record.learningErrorCount>0 ||
            record.correctCount>0 || record.mistakeCount>0 || record.timeoutCount>0 || record.bossReviewCount>0;
        if (record.firstLearnedAtUtc == 0 && !hadHistory) record.firstLearnedAtUtc = now;
        record.lastLearnedAtUtc = now;
        RefreshMastery(record);
    }

    private void RecordIndependentResult(WordProgress record,bool correct)
    {
        record.bossReviewCount++;
        record.lastReviewedAtUtc = NowUtc();
        record.lastIndependentReviewResult = correct ? IndependentReviewResult.Correct : IndependentReviewResult.Incorrect;
        if (correct)
        {
            record.bossReviewCorrectCount++;
            record.firstIndependentReviewAchieved = true;
            if (!string.IsNullOrEmpty(reviewChallengeId) && record.lastMasteryCreditChallengeId != reviewChallengeId &&
                record.lastFailedReviewChallengeId != reviewChallengeId)
            {
                if (record.consecutiveIndependentReviewCorrect < int.MaxValue) record.consecutiveIndependentReviewCorrect++;
                record.lastMasteryCreditChallengeId = reviewChallengeId;
            }
            RefreshMastery(record);
        }
        else { record.bossReviewErrorCount++; InvalidateReviewStreak(record); }
    }

    private void InvalidateReviewStreak(WordProgress record)
    {
        record.consecutiveIndependentReviewCorrect = 0;
        record.lastFailedReviewChallengeId = reviewChallengeId;
        if (record.masteryState == MasteryState.Mastered) record.masteryState = MasteryState.Reviewing;
        RefreshMastery(record);
    }

    public WordProgress GetLearningRecord(string wordId,LearningLanguage language)
    {
        if (string.IsNullOrWhiteSpace(wordId)) return null;
        EnsureProgressIndex();
        if (!progressByIdentity.TryGetValue(ProgressKey(wordId,language),out var record)) return null;
        RefreshMastery(record);
        return JsonUtility.FromJson<WordProgress>(JsonUtility.ToJson(record));
    }

    /// <summary>Read-only display projection of existing records, never a second save or record owner.</summary>
    public sealed class LearningRecordView
    {
        public string WordId { get; private set; }
        public string English { get; private set; }
        public string Japanese { get; private set; }
        public MasteryState State { get; private set; }
        public int LearningCount { get; private set; }
        public int ReviewCorrect { get; private set; }
        public int ReviewIncorrect { get; private set; }
        public int ConsecutiveCorrect { get; private set; }
        public long LastLearnedAtUtc { get; private set; }
        public IndependentReviewResult LastReviewResult { get; private set; }
        internal LearningRecordView(WordDefinition definition,WordProgress record)
        {
            WordId=definition.wordId; English=definition.english; Japanese=definition.japaneseMeaning;
            State=record!=null?record.masteryState:MasteryState.Unlearned;
            LearningCount=record?.learningCount ?? 0; ReviewCorrect=record?.bossReviewCorrectCount ?? 0;
            ReviewIncorrect=record!=null ? (int)System.Math.Min(int.MaxValue,(long)record.bossReviewErrorCount+System.Math.Max(0,record.bossReviewTimeoutCount-record.bossTimeoutsIncludedInErrors)) : 0; ConsecutiveCorrect=record?.consecutiveIndependentReviewCorrect ?? 0;
            LastLearnedAtUtc=record?.lastLearnedAtUtc ?? 0;
            LastReviewResult=record!=null?record.lastIndependentReviewResult:IndependentReviewResult.Unknown;
        }
    }
    public sealed class LearningRecordSnapshot
    {
        public readonly List<LearningRecordView> availableWords=new List<LearningRecordView>();
        public int cumulativeLearnedWords;
        public long independentCorrect, independentIncorrect;
    }

    public LearningRecordSnapshot GetLearningRecordSnapshot(LearningLanguage language)
    {
        EnsureProgressIndex();
        var snapshot=new LearningRecordSnapshot();
        // Aggregate once per stable ID + requested language, with no ordinary-input counts in review accuracy.
        foreach(var record in progressByIdentity.Values)
        {
            if(record.language!=language)continue;
            RefreshMastery(record);
            if(record.masteryState!=MasteryState.Unlearned)snapshot.cumulativeLearnedWords++;
            snapshot.independentCorrect+=System.Math.Max(0,record.bossReviewCorrectCount);
            snapshot.independentIncorrect+=System.Math.Max(0,record.bossReviewErrorCount)+(long)System.Math.Max(0,record.bossReviewTimeoutCount-record.bossTimeoutsIncludedInErrors);
        }
        var included=new HashSet<string>(System.StringComparer.Ordinal);
        for(int map=0;map<MapCount;map++)
        {
            if(!IsMapUnlocked(map))continue;
            var configuredWords=new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach(string spelling in MapWords(map))if(!string.IsNullOrWhiteSpace(spelling))configuredWords.Add(NormalizeAnswer(spelling));
            foreach(var definition in StageVocabulary(map))
            {
                if(definition==null || string.IsNullOrWhiteSpace(definition.wordId) || !configuredWords.Contains(NormalizeAnswer(definition.english)) || !included.Add(definition.wordId))continue;
                progressByIdentity.TryGetValue(ProgressKey(definition.wordId,language),out var record);
                snapshot.availableWords.Add(new LearningRecordView(definition,record));
            }
        }
        return snapshot;
    }

    public bool CanClaimFirstLearningReward(string wordId,LearningLanguage language,FirstLearningReward reward)
    {
        var record = GetLearningRecord(wordId,language);
        if (record == null) return false;
        switch (reward)
        {
            case FirstLearningReward.FirstLearning: return record.firstLearningAchieved && !record.firstLearningRewardClaimed;
            case FirstLearningReward.FirstIndependentReview: return record.firstIndependentReviewAchieved && !record.firstIndependentReviewRewardClaimed;
            case FirstLearningReward.FirstMastery: return record.firstMasteryAchieved && !record.firstMasteryRewardClaimed;
            default: return false;
        }
    }

    // Bookkeeping only: this API never grants coins. A later economy module may call it once per milestone.
    public bool TryMarkFirstLearningRewardClaimed(string wordId,LearningLanguage language,FirstLearningReward reward)
    {
        if (!saveLearningHistory || !CanClaimFirstLearningReward(wordId,language,reward)) return false;
        var record = progressByIdentity[ProgressKey(wordId,language)];
        switch (reward)
        {
            case FirstLearningReward.FirstLearning: record.firstLearningRewardClaimed = true; break;
            case FirstLearningReward.FirstIndependentReview: record.firstIndependentReviewRewardClaimed = true; break;
            case FirstLearningReward.FirstMastery: record.firstMasteryRewardClaimed = true; break;
            default: return false;
        }
        SaveLearningHistory();
        return true;
    }

    private int LearningGroup(string word)
    {
        var record = FindRecord(selectedMapIndex,word);
        if (record == null || record.masteryState == MasteryState.Unlearned) return 0;
        return record.masteryState == MasteryState.Mastered ? 2 : 1;
    }
    private static bool LastReviewFailed(WordProgress record) => record != null &&
        (record.lastIndependentReviewResult == IndependentReviewResult.Incorrect || record.lastIndependentReviewResult == IndependentReviewResult.Timeout);

    private void BuildNormalLearningQueue()
    {
        normalLearningQueue.Clear();
        if (!IsMapUnlocked(selectedMapIndex)) return;
        var groups = new[] { new List<string>(),new List<string>(),new List<string>() };
        var unique = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (string word in UniqueMapWords(selectedMapIndex))
            if (unique.Add(NormalWordKey(word))) groups[LearningGroup(word)].Add(word);
        for (int group=0;group<3;group++)
        {
            int category = group;
            groups[group].Sort((a,b)=>
            {
                var left = FindRecord(selectedMapIndex,a); var right = FindRecord(selectedMapIndex,b);
                if (category == 2)
                {
                    int age = (left?.lastReviewedAtUtc ?? 0).CompareTo(right?.lastReviewedAtUtc ?? 0);
                    if (age != 0) return age;
                }
                else if (category == 1)
                {
                    bool leftWrong = LastReviewFailed(left), rightWrong = LastReviewFailed(right);
                    if (leftWrong != rightWrong) return leftWrong ? -1 : 1;
                    if (leftWrong)
                    {
                        int recent = (right?.lastReviewedAtUtc ?? 0).CompareTo(left?.lastReviewedAtUtc ?? 0);
                        if (recent != 0) return recent;
                    }
                    int risk = ReviewWeight(right).CompareTo(ReviewWeight(left));
                    if (risk != 0) return risk;
                }
                int exposure = (left?.learningCount ?? 0).CompareTo(right?.learningCount ?? 0);
                return exposure != 0 ? exposure : string.CompareOrdinal(a,b);
            });
        }
        int count = Mathf.Min(normalActualWordGoal,unique.Count);
        if (count <= 0) return;
        float[] weights = ActiveLearningPolicy.Weights(); float sum = weights[0]+weights[1]+weights[2];
        int[] quotas = new int[3]; float[] fractions = new float[3]; int assigned = 0;
        for (int i=0;i<3;i++)
        {
            float exact = count*weights[i]/sum;
            quotas[i] = Mathf.FloorToInt(exact); fractions[i] = exact-quotas[i]; assigned += quotas[i];
        }
        for (;assigned<count;assigned++)
        {
            int best = 0; for (int i=1;i<3;i++) if (fractions[i]>fractions[best]) best=i;
            quotas[best]++; fractions[best]=-1;
        }
        var selected = new[] { new List<string>(),new List<string>(),new List<string>() };
        int total = 0;
        for (int i=0;i<3;i++)
            for (int j=0;j<Mathf.Min(quotas[i],groups[i].Count);j++) { selected[i].Add(groups[i][j]); total++; }
        // Fill shortages with other current-map categories before allowing any duplicate WordID.
        for (int i=0;i<3 && total<count;i++)
            for (int j=selected[i].Count;j<groups[i].Count && total<count;j++) { selected[i].Add(groups[i][j]); total++; }
        int[] used = new int[3];
        for (int position=0;position<total;position++)
        {
            int best=-1; float bestDebt=float.NegativeInfinity;
            for (int i=0;i<3;i++)
            {
                if (used[i]>=selected[i].Count) continue;
                float debt = (position+1f)*selected[i].Count/total-used[i];
                if (debt>bestDebt) { best=i; bestDebt=debt; }
            }
            normalLearningQueue.Add(selected[best][used[best]++]);
        }
    }

    private string SelectNormalLearningQuestion()
    {
        if (!IsMapUnlocked(selectedMapIndex)) return string.Empty;
        if (normalLearningQueue.Count == 0) BuildNormalLearningQueue();
        if (normalLearningQueue.Count == 0) return string.Empty;
        bool needsCoverage = normalRunWords.Count < normalActualWordGoal;
        int selected = normalLearningQueue.FindIndex(word=>!normalEnemyWords.Contains(NormalWordKey(word)) && (!needsCoverage || !normalRunWords.Contains(NormalWordKey(word))));
        if (selected<0) selected=normalLearningQueue.FindIndex(word=>!normalEnemyWords.Contains(NormalWordKey(word)));
        if (selected<0 && normalEnemyWords.Count<normalActualEnemyWordGoal)
        {
            // Prefer an unused contribution word at a batch boundary, without a minimum-attack gate.
            string supplement = null;
            foreach (string word in UniqueMapWords(selectedMapIndex))
            {
                if (normalEnemyWords.Contains(NormalWordKey(word))) continue;
                if (supplement == null) supplement = word;
                if (!normalRunWords.Contains(NormalWordKey(word))) { supplement=word; break; }
            }
            if (supplement != null)
            {
                normalLearningQueue.Add(supplement);
                selected = normalLearningQueue.Count-1;
            }
        }
        if (selected<0) selected=0;
        string candidate = normalLearningQueue[selected];
        if (candidate == currentWord && normalLearningQueue.Count>1)
        {
            foreach (string other in normalLearningQueue)
            {
                if (other == candidate) continue;
                if (normalEnemyWords.Contains(NormalWordKey(other)) != normalEnemyWords.Contains(NormalWordKey(candidate))) continue;
                if (needsCoverage && normalRunWords.Contains(NormalWordKey(other)) != normalRunWords.Contains(NormalWordKey(candidate))) continue;
                return other;
            }
        }
        return candidate;
    }

    private void LoadLearningHistory()
    {
        if (learningHistoryLoaded) return;
        learningHistoryLoaded = true;
        learningHistory = new WordProgressSave();
        if (!saveLearningHistory || !PlayerPrefs.HasKey(LearningHistoryKey)) return;
        string json = PlayerPrefs.GetString(LearningHistoryKey);
        try
        {
            WordProgressSave saved = JsonUtility.FromJson<WordProgressSave>(json);
            if (saved != null && saved.records != null)
            {
                // Older records had no map ID. Attribute only unambiguous spellings; keep ambiguous data intact.
                bool hasMapIds = json.Contains("\"mapIndex\"");
                if (!hasMapIds)
                {
                    EnsureDefaultMaps();
                    foreach (var record in saved.records)
                    {
                        if (record == null) continue;
                        int match = -1;
                        for (int m=0;m<maps.Count;m++)
                        {
                            if (maps[m]?.words == null) continue;
                            bool found = System.Array.Exists(maps[m].words,w => string.Equals(w,record.word,System.StringComparison.OrdinalIgnoreCase));
                            if (!found) continue;
                            if (match >= 0) { match = -1; break; }
                            match = m;
                        }
                        record.mapIndex = match;
                    }
                }
                learningHistory = saved;
            }
        }
        catch (System.ArgumentException)
        {
            string recoveryKey = LearningHistoryKey + ".UnreadableBackup";
            if (!PlayerPrefs.HasKey(recoveryKey)) PlayerPrefs.SetString(recoveryKey, json);
            PlayerPrefs.Save();
            Debug.LogWarning("学習データを読み込めませんでした。元データはバックアップに保持されています。");
        }
    }

    private void SaveLearningHistory()
    {
        if (!saveLearningHistory) return;
        learningHistory.version = 4;
        PlayerPrefs.SetString(LearningHistoryKey, JsonUtility.ToJson(learningHistory));
        PlayerPrefs.Save();
    }

    private static double ReviewWeight(WordProgress record)
    {
        if (record == null) return 0;
        double reviewRate = (record.bossReviewErrorCount+(double)System.Math.Max(0,record.bossReviewTimeoutCount-record.bossTimeoutsIncludedInErrors))/System.Math.Max(1,(long)record.bossReviewCount+System.Math.Max(0,record.bossReviewTimeoutCount-record.bossTimeoutsIncludedInErrors));
        double learningRate = System.Math.Min(1d,(double)(record.learningMistakeAttempts+record.learningTimeoutCount)/System.Math.Max(1,record.learningCount));
        double legacyRate = System.Math.Min(1d,(double)((long)record.mistakeCount+record.timeoutCount)/System.Math.Max(1,(long)record.correctCount+record.mistakeCount+record.timeoutCount));
        return reviewRate*2+learningRate+legacyRate*.25;
    }

    private string GetLearningStatus(string word)
    {
        if (!showLearningStatus || learningHistory.records == null) return string.Empty;
        foreach (WordProgress record in learningHistory.records)
        {
            if (record == null || record.language != LearningLanguage.English || record.word != word || record.mapIndex != selectedMapIndex) continue;
            return $"\n学習：{record.learningCount}回・正解{record.learningCorrectCount}・ミス{record.learningErrorCount} ／ 復習：{record.bossReviewCount}回・正解{record.bossReviewCorrectCount}";
        }
        return string.Empty;
    }

    public bool IsMapUnlocked(int mapIndex)
    {
        EnsureMapProgressLoaded();
        return mapIndex >= 0 && mapIndex < MapCount && BossProgression.GetStageState(maps[mapIndex].stageId,LearningLanguage.English)?.unlocked == true;
    }

    public string GetMapName(int mapIndex)
    {
        if (mapIndex < 0 || mapIndex >= MapCount || maps[mapIndex] == null) return $"MAP {mapIndex + 1}";
        return string.IsNullOrWhiteSpace(maps[mapIndex].displayName) ? $"MAP {mapIndex + 1}" : maps[mapIndex].displayName;
    }

    public bool SelectMap(int mapIndex)
    {
        if (!IsMapUnlocked(mapIndex)) return false;
        selectedMapIndex = mapIndex;
        return true;
    }

    private MapDefinition CurrentMap
    {
        get
        {
            EnsureDefaultMaps();
            if (maps == null || maps.Count == 0) return null;
            selectedMapIndex = Mathf.Clamp(selectedMapIndex, 0, maps.Count - 1);
            return maps[selectedMapIndex];
        }
    }

    private string[] ActiveBaseWords => MapWords(selectedMapIndex);

    private int NextStageIndex()
    {
        string next = CurrentMap?.nextStageId;
        if (string.IsNullOrWhiteSpace(next)) return -1;
        for (int i=0;i<MapCount;i++) if (maps[i] != null && maps[i].stageId == next && i != selectedMapIndex) return i;
        return -1;
    }

    private bool UnlockNextMap(int nextMap,bool previouslyUnlocked)
    {
        if (nextMap < 0 || !IsMapUnlocked(nextMap)) return false;
        // Retain the old scalar as a compatibility mirror, never as the new unlock authority.
        unlockedMapIndex = Mathf.Max(unlockedMapIndex,nextMap);
        PlayerPrefs.SetInt(MapUnlockKey,unlockedMapIndex); PlayerPrefs.Save();
        return !previouslyUnlocked;
    }

    public sealed class ClearedStageProgress
    {
        public string stageId, bigMapId;
        public int bigMapOrder, stageOrder;
    }
    public ClearedStageProgress GetHighestClearedProgress(LearningLanguage language = LearningLanguage.English)
    {
        EnsureMapProgressLoaded();
        MapDefinition highest = null;
        foreach (var stage in maps)
        {
            if (stage == null || BossProgression.GetStageState(stage.stageId,language)?.bossCleared != true) continue;
            if (highest == null || stage.bigMapOrder > highest.bigMapOrder || (stage.bigMapOrder == highest.bigMapOrder && stage.stageOrder > highest.stageOrder)) highest = stage;
        }
        return highest == null ? null : new ClearedStageProgress {stageId=highest.stageId,bigMapId=highest.bigMapId,bigMapOrder=highest.bigMapOrder,stageOrder=highest.stageOrder};
    }
    public int GetCompletedBigMapCount(LearningLanguage language = LearningLanguage.English)
    { EnsureMapProgressLoaded(); return BossProgression.GetCompletedBigMapCount(language); }

    private void EnsureMapProgressLoaded()
    {
        if (mapProgressLoaded) return;
        unlockedMapIndex = Mathf.Clamp(PlayerPrefs.GetInt(MapUnlockKey, 0), 0, Mathf.Max(0, MapCount - 1));
        selectedMapIndex = Mathf.Clamp(selectedMapIndex, 0, Mathf.Max(0, MapCount - 1));
        mapProgressLoaded = true;
        BossProgression.MigrateEntryStates(unlockedMapIndex);
        BossProgression.BindStages(maps,unlockedMapIndex);
    }

    private static List<WordDefinition> DefaultVocabulary(int mapIndex)
    {
        switch (mapIndex)
        {
            case 0: return new List<WordDefinition> { new WordDefinition { wordId="453164877fdf453cb6258be4d17b8fba", english="game", japaneseMeaning="ゲーム" }, new WordDefinition { wordId="a9df7667af3745eeb7266f43303c8855", english="music", japaneseMeaning="音楽" }, new WordDefinition { wordId="37f916a2a7d74bffb05f27986e41b35d", english="magic", japaneseMeaning="魔法" }, new WordDefinition { wordId="5e56387e108b4869a088dd362e74feba", english="player", japaneseMeaning="プレイヤー" } };
            case 1: return new List<WordDefinition> { new WordDefinition { wordId="53e1d60812c945c1af2e7f85e5349fe2", english="enemy", japaneseMeaning="敵" }, new WordDefinition { wordId="a499d7cc2bed4c3786bf7ba03b5590c0", english="market", japaneseMeaning="市場" }, new WordDefinition { wordId="e2abd65b74dd483abe1cd95aa84fe33a", english="system", japaneseMeaning="システム" }, new WordDefinition { wordId="70be34f024a04995818c5b62790577b1", english="power", japaneseMeaning="力" } };
            case 2: return new List<WordDefinition> { new WordDefinition { wordId="d0370f805f5240fc91a8c73c6a9c26a1", english="attack", japaneseMeaning="攻撃" }, new WordDefinition { wordId="28eab689052c47258ab8085400c776c7", english="battle", japaneseMeaning="戦闘" }, new WordDefinition { wordId="950e23fc958c463e94a8de9a6458d703", english="monster", japaneseMeaning="怪物" }, new WordDefinition { wordId="9ff84e6c5f5643ae89e3f50e3e9393bf", english="rhythm", japaneseMeaning="リズム" } };
            default: return new List<WordDefinition>();
        }
    }

    // Keeps map progression functional if an already-open Unity scene has not yet reloaded its new serialized map list.
    private void EnsureDefaultMaps()
    {
        if (maps != null && maps.Count > 0) return;
        maps = new List<MapDefinition>
        {
            new MapDefinition
            {
                displayName = "Meadow of Words",
                stageId = "68cd8975f7c04ddc898e7c4796e436df", bigMapId = "6a0f3f0fe5394598a5f41d03ca83c6a4", bigMapOrder = 1, stageOrder = 1,
                nextStageId = "36fca8b148c64def99535fae95e684c5",
                wordIds = new List<string> { "453164877fdf453cb6258be4d17b8fba", "a9df7667af3745eeb7266f43303c8855", "37f916a2a7d74bffb05f27986e41b35d", "5e56387e108b4869a088dd362e74feba" },
                words = new[] { "game", "music", "magic", "player" },
                vocabulary = DefaultVocabulary(0),
                normalEnemiesBeforeBoss = 3,
                normalEnemy = new EnemyProfile { displayName = "Slime", maxHP = 100, attackDamage = 10, approachTime = 5f, killReward = 15 },
                bossEnemy = new EnemyProfile { displayName = "Slime King", maxHP = 250, attackDamage = 20, approachTime = 4f, killReward = 60, isBoss = true }
            },
            new MapDefinition
            {
                displayName = "Crystal Cave",
                stageId = "36fca8b148c64def99535fae95e684c5", bigMapId = "d77e159d7f7b40c686d72da2ae966a3a", bigMapOrder = 2, stageOrder = 1,
                nextStageId = "09dd40e3fa4c4043a71b3813682890d1",
                wordIds = new List<string> { "53e1d60812c945c1af2e7f85e5349fe2", "a499d7cc2bed4c3786bf7ba03b5590c0", "e2abd65b74dd483abe1cd95aa84fe33a", "70be34f024a04995818c5b62790577b1" },
                words = new[] { "enemy", "market", "system", "power" },
                vocabulary = DefaultVocabulary(1),
                normalEnemiesBeforeBoss = 3,
                normalEnemy = new EnemyProfile { displayName = "Cave Slime", maxHP = 120, attackDamage = 12, approachTime = 4.7f, killReward = 20 },
                bossEnemy = new EnemyProfile { displayName = "Crystal King", maxHP = 300, attackDamage = 24, approachTime = 3.8f, killReward = 80, isBoss = true }
            },
            new MapDefinition
            {
                displayName = "Tower of Spells",
                stageId = "09dd40e3fa4c4043a71b3813682890d1", bigMapId = "4c364b8d3e74426f91a049d25f6465fa", bigMapOrder = 3, stageOrder = 1,
                nextStageId = "",
                wordIds = new List<string> { "d0370f805f5240fc91a8c73c6a9c26a1", "28eab689052c47258ab8085400c776c7", "950e23fc958c463e94a8de9a6458d703", "9ff84e6c5f5643ae89e3f50e3e9393bf" },
                words = new[] { "attack", "battle", "monster", "rhythm" },
                vocabulary = DefaultVocabulary(2),
                normalEnemiesBeforeBoss = 3,
                normalEnemy = new EnemyProfile { displayName = "Tower Slime", maxHP = 140, attackDamage = 15, approachTime = 4.4f, killReward = 25 },
                bossEnemy = new EnemyProfile { displayName = "Archmage Slime", maxHP = 360, attackDamage = 28, approachTime = 3.5f, killReward = 120, isBoss = true }
            }
        };
    }
}
