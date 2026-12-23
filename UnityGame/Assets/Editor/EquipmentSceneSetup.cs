using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class EquipmentSceneSetup
{
    [MenuItem("Tools/Equipment/Setup Sample Scene")]
    public static void SetupSampleScene()
    {
        const string scenePath = "Assets/Scenes/SampleScene.unity";
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != scenePath)
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        GameObject gameManagerObject = GameObject.Find("GameManager");
        GameObject canvasObject = GameObject.Find("Canvas");
        GameObject menuUIObject = GameObject.Find("MemuUI");
        OpeningManager openingManager = Object.FindAnyObjectByType<OpeningManager>(FindObjectsInactive.Include);
        WordJudge wordJudge = Object.FindAnyObjectByType<WordJudge>(FindObjectsInactive.Include);
        if (gameManagerObject == null || canvasObject == null || menuUIObject == null || openingManager == null || wordJudge == null)
            throw new System.InvalidOperationException("SampleScene is missing GameManager, Canvas, MemuUI, OpeningManager, or WordJudge.");

        GachaSystem oldGameManagerSystem = gameManagerObject.GetComponent<GachaSystem>();
        GachaSystem system = openingManager.GetComponent<GachaSystem>();
        if (system == null)
        {
            system = Undo.AddComponent<GachaSystem>(openingManager.gameObject);
            if (oldGameManagerSystem != null)
                EditorUtility.CopySerialized(oldGameManagerSystem, system);
        }
        if (oldGameManagerSystem != null && oldGameManagerSystem != system)
            Undo.DestroyObjectImmediate(oldGameManagerSystem);

        Undo.RecordObject(system, "Configure equipment system");
        Undo.RecordObject(wordJudge, "Connect equipment stats to combat");
        Undo.RecordObject(openingManager, "Connect equipment menu navigation");
        wordJudge.gachaSystem = system;
        if (system.equipmentCatalog == null || system.equipmentCatalog.Count == 0)
            system.equipmentCatalog = BuildTemporaryEquipmentCatalog();

        Transform canvas = canvasObject.transform;
        Transform oldPanel = canvas.Find("EquipmentPanel");
        if (oldPanel != null) Undo.DestroyObjectImmediate(oldPanel.gameObject);
        GameObject panel = CreatePanel(canvas);

        system.coinText = CreateText(panel.transform, "CoinText", "Coins: 0", new Vector2(16, -52), new Vector2(370, 28), 20);
        system.playerStatsText = CreateText(panel.transform, "PlayerStats", "ATK 2   DEF 0   Max HP 3", new Vector2(16, -82), new Vector2(390, 28), 18);
        system.messageText = CreateText(panel.transform, "MessageText", "", new Vector2(16, -110), new Vector2(390, 28), 16);

        Button pullButton = CreateButton(panel.transform, "PullButton", "Pull x1 (100 Coins)", new Vector2(16, -145), new Vector2(195, 38));
        UnityEventTools.AddPersistentListener(pullButton.onClick, system.PullOne);
        system.pullButtonText = pullButton.GetComponentInChildren<TextMeshProUGUI>();
        Button unequipButton = CreateButton(panel.transform, "UnequipButton", "Unequip", new Vector2(219, -145), new Vector2(195, 38));
        UnityEventTools.AddPersistentListener(unequipButton.onClick, system.Unequip);

        Button panelBackButton = CreateButton(panel.transform, "ReturnToMenuButton", "Back to Menu", new Vector2(222, -12), new Vector2(192, 34));
        UnityEventTools.AddPersistentListener(panelBackButton.onClick, openingManager.ReturnToMenuFromEquipment);

        GameObject scrollObject = new GameObject("InventoryScroll", typeof(RectTransform), typeof(ScrollRect));
        scrollObject.transform.SetParent(panel.transform, false);
        RectTransform scrollRect = (RectTransform)scrollObject.transform;
        SetTopLeftRect(scrollRect, new Vector2(16, -194), new Vector2(398, 296));

        GameObject viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportObject.transform.SetParent(scrollObject.transform, false);
        RectTransform viewport = (RectTransform)viewportObject.transform;
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        viewportObject.GetComponent<Image>().color = new Color(1, 1, 1, 0.015f);

        GameObject contentObject = new GameObject("InventoryContent", typeof(RectTransform));
        contentObject.transform.SetParent(viewportObject.transform, false);
        RectTransform content = (RectTransform)contentObject.transform;
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0, 0);

        ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        system.inventoryRoot = content;

        Transform oldMenuEntry = menuUIObject.transform.Find("EquipmentGachaButton");
        if (oldMenuEntry != null) Undo.DestroyObjectImmediate(oldMenuEntry.gameObject);
        RectTransform exitButton = menuUIObject.transform.Find("ExitButton") as RectTransform;
        if (exitButton != null)
        {
            Undo.RecordObject(exitButton, "Make room for equipment menu entry");
            exitButton.anchoredPosition = new Vector2(0f, 0f);
        }
        Button menuEntry = CreateButton(menuUIObject.transform, "EquipmentGachaButton", "EQUIPMENT / GACHA", new Vector2(0, 70), new Vector2(300, 55));
        RectTransform menuEntryRect = (RectTransform)menuEntry.transform;
        menuEntryRect.anchorMin = new Vector2(0.5f, 0.5f);
        menuEntryRect.anchorMax = new Vector2(0.5f, 0.5f);
        menuEntryRect.pivot = new Vector2(0.5f, 0.5f);
        UnityEventTools.AddPersistentListener(menuEntry.onClick, openingManager.OpenEquipmentFromMenu);

        openingManager.equipmentPanel = panel;
        openingManager.equipmentPanelBackButton = panelBackButton.gameObject;
        panel.SetActive(false);
        panelBackButton.gameObject.SetActive(false);
        EditorUtility.SetDirty(system);
        EditorUtility.SetDirty(wordJudge);
        EditorUtility.SetDirty(openingManager);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Equipment system configured in SampleScene.");
    }

    private static GameObject CreatePanel(Transform parent)
    {
        GameObject panel = new GameObject("EquipmentPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)panel.transform;
        rect.anchorMin = new Vector2(1, 0);
        rect.anchorMax = new Vector2(1, 0);
        rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-20, 20);
        rect.sizeDelta = new Vector2(430, 510);
        panel.GetComponent<Image>().color = new Color(0.055f, 0.07f, 0.095f, 0.94f);
        CreateText(panel.transform, "Title", "EQUIPMENT / GACHA", new Vector2(16, -12), new Vector2(200, 34), 24);
        return panel;
    }

    private static System.Collections.Generic.List<GachaSystem.EquipmentDefinition> BuildTemporaryEquipmentCatalog()
    {
        string[] names = { "Traveler's Blade", "Guardian Shield", "Hunter's Bow", "Mithril Sword", "Sage's Staff", "Dragon Scale Armor", "Starlight Blade", "Ancient Holy Shield" };
        var catalog = new System.Collections.Generic.List<GachaSystem.EquipmentDefinition>();
        for (int tier = 0; tier < 4; tier++)
        {
            GachaSystem.Rarity rarity = (GachaSystem.Rarity)tier;
            for (int variant = 0; variant < 2; variant++)
            {
                string id = $"{rarity}_{variant}";
                catalog.Add(new GachaSystem.EquipmentDefinition
                {
                    id = id,
                    displayName = names[tier * 2 + variant],
                    rarity = rarity,
                    minAtk = 1 + tier * 2,
                    maxAtk = 3 + tier * 3,
                    minDef = tier,
                    maxDef = 1 + tier * 2,
                    minMaxHp = tier,
                    maxMaxHp = 1 + tier * 2,
                    appearanceId = id,
                    attackEffectId = id
                });
            }
        }
        return catalog;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string value, Vector2 topLeft, Vector2 size, float fontSize)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)textObject.transform;
        SetTopLeftRect(rect, topLeft, size);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null) text.font = font;
        return text;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 topLeft, Vector2 size)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        SetTopLeftRect(rect, topLeft, size);
        buttonObject.GetComponent<Image>().color = new Color(0.2f, 0.29f, 0.43f, 1);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        CreateText(buttonObject.transform, "Label", label, Vector2.zero, size, 17).alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static void SetTopLeftRect(RectTransform rect, Vector2 topLeft, Vector2 size)
    {
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = size;
    }
}
