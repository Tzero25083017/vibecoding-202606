using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class OpeningManager : MonoBehaviour
{
    // オープニング動画
    // Opening video
    public VideoPlayer openingVideo;

    public VideoPlayer howToPlayVideo;
    public GameObject howToPlayScreen;

    // メニュー背景動画
    // Menu background video
    public VideoPlayer menuVideo;

    // オープニング画面
    // Opening screen
    public GameObject openingScreen;

    // メニュー背景
    // Menu background
    public GameObject menuBackground;

    // メニューUI
    // Menu UI
    public GameObject menuUI;

    // ゲーム本体
    // Main game
    public GameObject gameRoot;

    // ゲームUI
    // Game UI
    public GameObject gameUI;

    // リザルト画面
    // Result screen
    public GameObject resultUI;
    public GameObject equipmentPanel;
    public GameObject equipmentPanelBackButton;

    // 音楽・ビート管理
    // Music and beat manager
    public MusicBeatManager musicBeatManager;

    // HOW TO PLAY再生中かどうか
    // Whether HOW TO PLAY is playing
    private bool isHowToPlayPlaying = false;
    private GameObject mapSelectUI;
    private WordRpg.EquipmentUI.EquipmentWindow equipmentWindow;
    private WordRpg.LearningUI.LearningRecordsWindow learningRecordsWindow;

    void Start()
    {
        ApplySceneTypography();
        ConfigureEquipmentStyle();
        equipmentWindow = GetComponent<WordRpg.EquipmentUI.EquipmentWindow>();
        if (equipmentWindow == null) equipmentWindow = gameObject.AddComponent<WordRpg.EquipmentUI.EquipmentWindow>();
        equipmentWindow.Initialize(this, GetComponent<GachaSystem>());
        learningRecordsWindow = GetComponent<WordRpg.LearningUI.LearningRecordsWindow>();
        if (learningRecordsWindow == null) learningRecordsWindow = gameObject.AddComponent<WordRpg.LearningUI.LearningRecordsWindow>();
        learningRecordsWindow.Initialize(this, gameRoot.GetComponentInChildren<WordJudge>(true));
        // ゲーム本体を停止
        // Disable the main game
        gameRoot.SetActive(false);
        gameUI.SetActive(false);
        SetEquipmentVisible(false);

        howToPlayScreen.SetActive(false);

        // メニューを非表示
        // Hide the menu
        menuBackground.SetActive(false);
        menuUI.SetActive(false);

        // オープニングを表示
        // Show the opening
        openingScreen.SetActive(true);

        // オープニングを再生
        // Play the opening
        openingVideo.Play();

        openingVideo.loopPointReached += OnOpeningFinished;
    }

    void OnOpeningFinished(VideoPlayer vp)
    {
        // オープニングを終了
        // Hide the opening
        openingScreen.SetActive(false);

        // メニューを表示
        // Show the menu
        menuBackground.SetActive(true);
        menuUI.SetActive(true);

        // メニュー背景動画を再生
        // Play the menu background video
        menuVideo.Play();
    }

    public void StartGame()
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        if (equipmentWindow != null) equipmentWindow.Hide(false);
        SetEquipmentVisible(false);
        WordJudge wordJudge = gameRoot != null ? gameRoot.GetComponentInChildren<WordJudge>(true) : null;
        if (wordJudge != null && wordJudge.MapCount > 0)
        {
            ShowMapSelection(wordJudge);
            return;
        }
        BeginGame(0);
    }

    private void BeginGame(int mapIndex, bool bossBattle = false)
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        if (equipmentWindow != null) equipmentWindow.Hide(false);
        // メニューを終了
        // Hide the menu
        menuUI.SetActive(false);
        menuBackground.SetActive(false);

        // メニュー動画を停止
        // Stop the menu video
        menuVideo.Stop();
        if (equipmentPanelBackButton != null) equipmentPanelBackButton.SetActive(false);

        // リザルト画面を閉じる
        // Hide the result screen
        resultUI.SetActive(false);

        // ゲーム本体を表示する
        // Show the main game
        gameRoot.SetActive(true);
        gameUI.SetActive(true);
        SetEquipmentVisible(false);

        // WordJudgeをリセットする
        // Reset WordJudge
        WordJudge wordJudge = gameRoot.GetComponentInChildren<WordJudge>();

        if (wordJudge != null)
        {
            wordJudge.SelectMap(mapIndex);
            wordJudge.ResetGame();
            if (bossBattle && !wordJudge.QueueBossChallenge())
            {
                ReturnToMapSelection();
                return;
            }
        }

        if (musicBeatManager != null)
        {
            musicBeatManager.ResetMusicGame();
        }
    }

    private void ShowMapSelection(WordJudge wordJudge)
    {
        if (mapSelectUI != null) Destroy(mapSelectUI);
        menuUI.SetActive(false);

        Transform canvas = resultUI != null ? resultUI.transform.parent : null;
        if (canvas == null) return;

        mapSelectUI = new GameObject("MapSelection", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        mapSelectUI.layer = canvas.gameObject.layer;
        mapSelectUI.transform.SetParent(canvas, false);
        RectTransform panel = mapSelectUI.GetComponent<RectTransform>();
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        mapSelectUI.GetComponent<Image>().color = new Color(0.025f, 0.035f, 0.07f, 0.93f);

        CreateMapText(mapSelectUI.transform, "MAP SELECT", new Vector2(0f, 330f), new Vector2(800f, 70f), 42f, Color.white);
        for (int i = 0; i < wordJudge.MapCount; i++)
        {
            int mapIndex = i;
            bool unlocked = wordJudge.IsMapUnlocked(i);
            bool normalComplete = wordJudge.IsNormalLearningComplete(i);
            bool bossUnlocked = wordJudge.IsBossChallengeUnlocked(i);
            bool bossComplete = wordJudge.IsMapBossComplete(i);
            float y = 230f-i*150f;
            CreateMapText(mapSelectUI.transform,$"MAP {i+1} - {wordJudge.GetMapName(i)}"+(normalComplete?"  通常クリア":""),new Vector2(0,y),new Vector2(850,40),26,Color.white);
            CreateMapButton(mapSelectUI.transform,unlocked?"通常戦闘":"通常戦闘・未解放",new Vector2(-155,y-45),unlocked,()=>BeginSelectedMap(mapIndex,false),280);
            CreateMapButton(mapSelectUI.transform,bossComplete?"BOSS戦・クリア済み":bossUnlocked?"BOSS戦":"BOSS戦・未解放",new Vector2(155,y-45),bossUnlocked,()=>BeginSelectedMap(mapIndex,true),280);
            CreateMapText(mapSelectUI.transform,wordJudge.GetBossUnlockHint(i),new Vector2(0,y-88),new Vector2(900,34),20,new Color(.8f,.77f,.87f));
        }
        CreateMapButton(mapSelectUI.transform,"BACK",new Vector2(0,-270),true,CloseMapSelection);
    }

    private void BeginSelectedMap(int mapIndex, bool bossBattle = false)
    {
        var battle = gameRoot.GetComponentInChildren<WordJudge>(true);
        if (battle == null || !battle.IsMapUnlocked(mapIndex) || (bossBattle && !battle.IsBossChallengeUnlocked(mapIndex))) return;
        if (mapSelectUI != null) Destroy(mapSelectUI);
        mapSelectUI = null;
        BeginGame(mapIndex,bossBattle);
    }

    public void ReturnToMapSelection()
    {
        BackToMenu();
        StartGame();
    }

    private void CloseMapSelection()
    {
        if (mapSelectUI != null) Destroy(mapSelectUI);
        mapSelectUI = null;
        menuUI.SetActive(true);
    }

    private void CreateMapButton(Transform parent, string label, Vector2 position, bool interactable, UnityEngine.Events.UnityAction onClick, float width = 580f)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.layer = parent.gameObject.layer;
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, 54f);
        Image image = buttonObject.GetComponent<Image>();
        image.color = interactable ? new Color(0.18f, 0.28f, 0.42f, 1f) : new Color(0.12f, 0.12f, 0.14f, 0.8f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.interactable = interactable;
        button.onClick.AddListener(onClick);
        CreateMapText(buttonObject.transform, label, Vector2.zero, rect.sizeDelta, 24f, interactable ? Color.white : new Color(0.55f, 0.55f, 0.55f));
    }

    private void CreateMapText(Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI tmp = textObject.GetComponent<TextMeshProUGUI>();
        tmp.font = TMP_Settings.defaultFontAsset;
        SupportJapanese(tmp);
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
    }

    private static TMP_FontAsset readableFont;
    private static bool fontResolved;

    public static TMP_FontAsset ReadableUIFont
    {
        get
        {
            if (fontResolved) return readableFont;
            fontResolved = true;
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string family in new[] { "Noto Sans JP", "Noto Sans CJK JP", "Yu Gothic", "Meiryo" })
            {
                if (System.Array.IndexOf(installed, family) < 0) continue;
                readableFont = TMP_FontAsset.CreateFontAsset(family, "Regular");
                if (readableFont != null) break;
            }
            if (readableFont == null) readableFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (readableFont != null) readableFont.isMultiAtlasTexturesEnabled = true;
            return readableFont;
        }
    }

    public static void SupportJapanese(TMP_Text label)
    {
        if (label == null) return;
        if (ReadableUIFont != null) label.font = ReadableUIFont;
        label.fontStyle = FontStyles.Normal;
        label.characterSpacing = 0.5f;
        label.lineSpacing = 5f;
        label.outlineWidth = 0f;
        var padding = label.margin;
        label.margin = new Vector4(Mathf.Max(3,padding.x), Mathf.Max(2,padding.y), Mathf.Max(3,padding.z), Mathf.Max(2,padding.w));
    }

    private void ApplySceneTypography()
    {
        foreach (var sceneRoot in gameObject.scene.GetRootGameObjects())
            foreach (var label in sceneRoot.GetComponentsInChildren<TMP_Text>(true))
            {
                // Preserve only the main-menu title/logo artwork typography.
                bool menuTitle = menuUI != null && label.transform.IsChildOf(menuUI.transform)
                    && (label.name == "Title" || label.name.IndexOf("Logo", System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (!menuTitle) SupportJapanese(label);
            }
    }

    private void SetEquipmentVisible(bool visible)
    {
        if (equipmentPanel == null) return;
        CanvasGroup group = equipmentPanel.GetComponent<CanvasGroup>();
        if (group == null) group = equipmentPanel.AddComponent<CanvasGroup>();
        group.interactable = visible;
        group.blocksRaycasts = visible;
        if (!visible)
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(equipmentPanel.transform))
                events.SetSelectedGameObject(null);
            foreach (AudioSource source in equipmentPanel.GetComponentsInChildren<AudioSource>(true))
                source.Stop();
            foreach (ParticleSystem particles in equipmentPanel.GetComponentsInChildren<ParticleSystem>(true))
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (Animator animator in equipmentPanel.GetComponentsInChildren<Animator>(true))
                if (animator.isActiveAndEnabled) animator.Rebind();
        }
        GachaSystem system = GetComponent<GachaSystem>();
        if (system != null) system.SetPresentationVisible(visible);
        equipmentPanel.SetActive(visible);
        if (equipmentPanelBackButton != null) equipmentPanelBackButton.SetActive(visible);
    }

    private void ConfigureEquipmentStyle()
    {
        if (equipmentPanel == null) return;
        TMP_Text reference = null;
        foreach (TMP_Text text in menuUI.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.font != null && text.font.name.Contains("PressStart"))
            {
                reference = text;
                break;
            }
        }
        if (reference == null) reference = menuUI.GetComponentInChildren<TMP_Text>(true);
        if (reference == null) return;
        GachaSystem system = GetComponent<GachaSystem>();
        if (system != null)
        {
            system.uiFont = ReadableUIFont != null ? ReadableUIFont : reference.font;
            system.inventoryRowHeight = 64f;
        }

        RectTransform panel = equipmentPanel.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(1000f, 820f);
        Image background = panel.GetComponent<Image>();
        if (background != null) background.color = new Color(0.045f, 0.035f, 0.085f, 0.98f);
        Outline frame = panel.GetComponent<Outline>();
        if (frame == null) frame = panel.gameObject.AddComponent<Outline>();
        frame.effectColor = new Color(0.75f, 0.65f, 0.95f, 1f);
        frame.effectDistance = new Vector2(4f, -4f);
        foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            text.font = reference.font;
            SupportJapanese(text);
            text.color = new Color(0.95f, 0.93f, 1f);
            text.fontSize = 20f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 24f;
            text.raycastTarget = false;
        }
        foreach (Button button in panel.GetComponentsInChildren<Button>(true))
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(10f,4f);
                label.rectTransform.offsetMax = new Vector2(-10f,-4f);
                label.alignment = TextAlignmentOptions.Center;
            }
            Image image = button.GetComponent<Image>();
            if (image != null) image.color = new Color(0.17f, 0.1f, 0.3f, 1f);
            Outline border = button.GetComponent<Outline>();
            if (border == null) border = button.gameObject.AddComponent<Outline>();
            border.effectDistance = new Vector2(2f, -2f);
            border.effectColor = new Color(0.65f, 0.5f, 0.85f);
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
        }
        // Keep legacy objects/references intact, but remove all equipment controls from this view.
        foreach (string name in new[] { "PlayerStats", "UnequipButton", "InventoryScroll" })
        {
            Transform legacy = panel.Find(name);
            if (legacy != null) legacy.gameObject.SetActive(false);
        }
        if (system != null)
        {
            if (system.playerStatsText != null) system.playerStatsText.gameObject.SetActive(false);
            if (system.inventoryText != null) system.inventoryText.gameObject.SetActive(false);
            if (system.inventoryRoot != null) system.inventoryRoot.gameObject.SetActive(false);
        }
        SetEquipmentRect("Title", new Vector2(24,-20), new Vector2(760,44));
        SetEquipmentRect("ReturnToMenuButton", new Vector2(852,-20), new Vector2(124,44));
        SetEquipmentRect("CoinText", new Vector2(24,-78), new Vector2(952,36));
        SetEquipmentRect("MessageText", new Vector2(36,-590), new Vector2(928,112));
        SetEquipmentRect("PullButton", new Vector2(300,-734), new Vector2(400,56));
        Transform title = panel.Find("Title");
        if (title != null) title.GetComponent<TMP_Text>().text = "GACHA";
        if (system != null && system.messageText != null)
        {
            system.messageText.alignment = TextAlignmentOptions.Center;
            system.messageText.fontSizeMin = 18; system.messageText.fontSizeMax = 24;
        }
        Transform display = panel.Find("RouletteDisplayRoot");
        if (display == null)
        {
            var reserved = new GameObject("RouletteDisplayRoot", typeof(RectTransform), typeof(Image));
            reserved.layer = panel.gameObject.layer;
            reserved.transform.SetParent(panel,false);
            var backdrop = reserved.GetComponent<Image>();
            backdrop.color = new Color(.065f,.045f,.105f,1f); backdrop.raycastTarget = false;
            var border = reserved.AddComponent<Outline>();
            border.effectColor = new Color(.35f,.25f,.48f); border.effectDistance = new Vector2(2,-2);
            display = reserved.transform;
        }
        SetEquipmentRect("RouletteDisplayRoot", new Vector2(24,-132), new Vector2(952,430));
        if (system != null)
        {
            Transform pull = panel.Find("PullButton");
            system.ConfigureGachaView(pull != null ? pull.GetComponent<Button>() : null, display);
        }
        if (equipmentPanelBackButton != null)
        {
            TMP_Text close = equipmentPanelBackButton.GetComponentInChildren<TMP_Text>(true);
            if (close != null) close.text = "とじる";
        }
    }

    private void SetEquipmentRect(string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = equipmentPanel.transform.Find(name) as RectTransform;
        if (rect == null) return;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void OpenLearningRecords()
    {
        if (gameRoot != null && gameRoot.activeInHierarchy) return;
        if (menuUI == null || !menuUI.activeInHierarchy) return;
        SetEquipmentVisible(false);
        if (equipmentWindow != null) equipmentWindow.Hide(false);
        if (learningRecordsWindow != null) learningRecordsWindow.Show();
    }

    public void OpenEquipmentManagement()
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        if (gameRoot != null && gameRoot.activeInHierarchy) return;
        SetEquipmentVisible(false);
        if (equipmentWindow != null) equipmentWindow.Show();
    }

    public void OpenEquipmentFromMenu()
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        if (equipmentWindow != null) equipmentWindow.Hide(false);
        if (gameRoot.activeInHierarchy) return;
        menuUI.SetActive(false);
        ConfigureEquipmentStyle();
        SetEquipmentVisible(true);
    }

    public void ReturnToMenuFromEquipment()
    {
        SetEquipmentVisible(false);
        menuBackground.SetActive(true);
        menuUI.SetActive(true);
        if (menuVideo != null && !menuVideo.isPlaying) menuVideo.Play();
    }

    public void BackToMenu()
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        if (equipmentWindow != null) equipmentWindow.Hide(false);
        if (musicBeatManager != null) musicBeatManager.StopMusicGame();
        if (mapSelectUI != null) { mapSelectUI.SetActive(false); Destroy(mapSelectUI); mapSelectUI = null; }
        // ゲーム本体を停止する
        // Disable the main game
        gameRoot.SetActive(false);

        // ゲームUIを非表示にする
        // Hide the game UI
        gameUI.SetActive(false);
        SetEquipmentVisible(false);

        // リザルト画面を非表示にする
        // Hide the result screen
        resultUI.SetActive(false);

        // メニュー背景を表示する
        // Show the menu background
        menuBackground.SetActive(true);

        // メニューUIを表示する
        // Show the menu UI
        menuUI.SetActive(true);

        // メニュー背景動画を再生する
        // Play the menu background video
        menuVideo.Play();
    }

    // ゲームを最初からやり直す
    // Restart the game from the beginning
    public void RetryGame()
    {
        // リザルト画面を閉じる
        // Hide result screen
        resultUI.SetActive(false);

        // ゲーム本体を表示する
        // Show the main game
        gameRoot.SetActive(true);

        // ゲームUIを表示する
        // Show the game UI
        gameUI.SetActive(true);
        SetEquipmentVisible(false);
        if (equipmentPanelBackButton != null) equipmentPanelBackButton.SetActive(false);

        // WordJudgeを取得する
        // Get WordJudge
        WordJudge wordJudge = gameRoot.GetComponentInChildren<WordJudge>();

        if (wordJudge != null)
        {
            bool retryBoss = wordJudge.IsBossBattle;
            wordJudge.ResetGame();
            if (retryBoss && !wordJudge.QueueBossChallenge())
            {
                ReturnToMapSelection();
                return;
            }
        }

        if (musicBeatManager != null)
        {
            musicBeatManager.ResetMusicGame();
        }
    }

    // HOW TO PLAY動画を再生する
    // Play the HOW TO PLAY video
    public void PlayHowToPlay()
    {
        if (learningRecordsWindow != null) learningRecordsWindow.Hide(false);
        menuUI.SetActive(false);
        menuBackground.SetActive(false);
        menuVideo.Stop();

        howToPlayScreen.SetActive(true);

        howToPlayVideo.time = 0;
        howToPlayVideo.Play();

        isHowToPlayPlaying = true;

        howToPlayVideo.loopPointReached += OnHowToPlayFinished;
    }

    // HOW TO PLAY終了後、メニューに戻る
    // Return to the menu after HOW TO PLAY ends
    void OnHowToPlayFinished(VideoPlayer vp)
    {
        isHowToPlayPlaying = false;

        howToPlayScreen.SetActive(false);

        menuBackground.SetActive(true);
        menuUI.SetActive(true);
        menuVideo.Play();
    }


    void Update()
    {
        if (isHowToPlayPlaying &&
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SkipHowToPlay();
        }
    }

    // HOW TO PLAYをスキップする
    // Skip HOW TO PLAY
    public void SkipHowToPlay()
    {
        isHowToPlayPlaying = false;

        if (howToPlayVideo != null)
        {
            howToPlayVideo.Stop();
        }

        if (howToPlayScreen != null)
        {
            howToPlayScreen.SetActive(false);
        }

        menuBackground.SetActive(true);
        menuUI.SetActive(true);
        menuVideo.Play();
    }
}
