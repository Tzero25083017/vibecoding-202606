using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class GachaSystem : MonoBehaviour
{
    // N=0 remains deserialize-only compatibility; all new draws use the three active rarities.
    public enum Rarity { N=0, R=1, SR=2, SSR=3 }
    // Keep persisted numeric IDs, including the retired shoe ID.
    public enum EquipmentSlot { Weapon = 0, Head = 1, UpperBody = 2, LowerBody = 3, Shoes = 4, Necklace = 5 }
    public static bool IsActiveSlot(EquipmentSlot slot) => Enum.IsDefined(typeof(EquipmentSlot), slot) && slot != EquipmentSlot.Shoes;

    [Serializable]
    public class Equipment
    {
        public string id;
        public string instanceId;
        public bool isLocked;
        public string displayName;
        public Rarity rarity;
        public int atk;
        public int def;
        public int maxHp;
        public int spd; // Optional additive field; old saves deserialize as zero.
        [Min(0)] public int enhancementLevel; // Additive save field, old items default to zero.
        public int balanceVersion;
        public string appearanceId;
        public string attackEffectId;
        public EquipmentSlot slot;
        public string specialEffectId;
        public string specialEffectDescription;
    }

    [Serializable]
    public class EquipmentDefinition
    {
        public string id;
        public string displayName;
        public Rarity rarity;
        public Sprite icon;
        public Sprite equippedSprite;
        public int minAtk;
        public int maxAtk;
        public int minDef;
        public int maxDef;
        public int minMaxHp;
        public int maxMaxHp;
        public int minSpd;
        public int maxSpd;
        public string appearanceId;
        public string attackEffectId;
        public EquipmentSlot slot;
        public string specialEffectId;
        public string specialEffectDescription;
    }

    [Serializable]
    private class SaveData
    {
        public long coins; // Same JSON field: old integer balances read without conversion loss.
        public string goldRemainder="0";
        public List<GoldTransaction> goldTransactions=new List<GoldTransaction>();
        public List<string> economicWordIds=new List<string>(), economicBossIds=new List<string>();
        public bool economicHistoryInitialized;
        public int highestEconomicProgress;
        public List<MaterialBalance> materials=new List<MaterialBalance>();
        public List<MaterialReceipt> materialReceipts=new List<MaterialReceipt>();
        public List<Equipment> inventory = new List<Equipment>();
        public int equippedIndex = -1; // Weapon alias retained for old callers/saves.
        public int loadoutVersion;
        public List<int> equippedSlots;
    }

    [Header("Temporary Test Values (Not Final Balance)")]
    [HideInInspector] public int pullCost = 100; // Legacy Inspector field; EconomyBalance is authoritative.
    [HideInInspector] public float nRate = 0f; // Legacy serialized field, never used to draw.
    [Range(0, 100)] public float rRate = 85f;
    [Range(0, 100)] public float srRate = 12f;
    [Range(0, 100)] public float ssrRate = 3f;
    [HideInInspector] public int coinPerGoodKill = 10; // Legacy serialization only.
    [HideInInspector] public int coinPerPerfectKill = 15; // Legacy serialization only.
    [Header("Temporary Test Equipment Catalog (Replace After Balance Is Confirmed)")]
    public WordRpg.EquipmentData.EquipmentCatalog catalogAsset;
    [Tooltip("Legacy definitions retained for old equipment IDs; active pool comes from Catalog Asset.")]
    public List<EquipmentDefinition> equipmentCatalog = new List<EquipmentDefinition>();
    [Header("Base Player Stats (Adjustable in Inspector)")]
    public int baseAtk = 10;
    public int baseDef = 5;
    public int baseMaxHp = 100;
    [Min(0)] public int baseSpd = 10; // Temporary configuration, not final PvP balance.
    private int lastSuccessfulPullFrame = -1;
    public TextMeshProUGUI coinText;
    public TextMeshProUGUI inventoryText;
    public TextMeshProUGUI messageText;
    public TextMeshProUGUI playerStatsText;
    public TextMeshProUGUI pullButtonText;
    public RectTransform inventoryRoot;
    public float inventoryRowHeight = 64f;

    [System.NonSerialized] public TMP_FontAsset uiFont;
    private bool presentationVisible;
    private bool pullPresentationBusy;
    public event Action InventoryChanged;
    public event Action<EquipmentSlot, Equipment> SlotEquipmentChanged;
    public event Action<Equipment> PullResultReady;
    public event Action PullPresentationClosed;
    [Header("Optional presentation adapter (instant results by default)")]
    public bool useExternalPullPresentation;
    public event Action<int> PullPresentationStarted;
    public event Action<int, Equipment, Rarity> RouletteAnimationRequested;
    public event Action<int> RollingSoundRequested;
    public event Action<int> HoleSoundRequested;
    public event Action<Equipment> PullResultDisplayed;
    public Transform RouletteDisplayRoot { get; private set; }
    public int ActivePullPresentationId { get; private set; }
    private Equipment pendingPullResult;
    private Button presentationPullButton;
    private bool standaloneGachaView;

    public void ConfigureGachaView(Button button, Transform displayRoot)
    {
        standaloneGachaView = true;
        presentationPullButton = button;
        RouletteDisplayRoot = displayRoot;
        ConfigureResultImage();
        if (displayRoot != null)
        {
            var roulette = displayRoot.GetComponent<WordRpg.GachaPresentation.TeamRoulettePresentation>();
            if (roulette == null) roulette = displayRoot.gameObject.AddComponent<WordRpg.GachaPresentation.TeamRoulettePresentation>();
            roulette.Initialize(this);
        }
        UpdatePullButton();
    }
    private void UpdatePullButton()
    {
        if (presentationPullButton != null) presentationPullButton.interactable = presentationVisible && !pullPresentationBusy;
    }
    public void SetPullPresentationBusy(bool busy)
    {
        if (!busy && pendingPullResult != null) { CompletePullPresentation(ActivePullPresentationId); return; }
        pullPresentationBusy = busy && presentationVisible;
        UpdatePullButton();
    }
    // Animation adapters call these with the ID supplied at presentation start.
    public void RequestRollingSound(int id)
    {
        if (id == ActivePullPresentationId && presentationVisible && pullPresentationBusy) RollingSoundRequested?.Invoke(id);
    }
    public void RequestHoleSound(int id)
    {
        if (id == ActivePullPresentationId && presentationVisible && pullPresentationBusy) HoleSoundRequested?.Invoke(id);
    }
    public void CompletePullPresentation(int id)
    {
        if (id != ActivePullPresentationId || !presentationVisible || pendingPullResult == null) return;
        Equipment item = pendingPullResult;
        pendingPullResult = null;
        // Keep input locked until the result has been displayed.
        ShowResultImage(item);
        ShowMessage($"獲得： {GetEquipmentName(item)}\nレア度： {RarityLabel(item.rarity)}\nATK +{item.atk}  DEF +{item.def}  HP +{item.maxHp}  SPD +{item.spd}");
        PullResultDisplayed?.Invoke(JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(item)));
        pullPresentationBusy = false;
        UpdatePullButton();
    }

    public void SetPresentationVisible(bool visible)
    {
        presentationVisible = visible;
        if (!visible)
        {
            pendingPullResult = null; ActivePullPresentationId++;
            pullPresentationBusy = false; StopAllCoroutines(); PullPresentationClosed?.Invoke();
        }
        else RefreshUI();
        UpdatePullButton();
    }

    private const string SaveKey = "GachaSystem.Save.v1";
    private SaveData data;
    public bool IsInitialized => data != null;

    public bool TryGetEquipment(int index, out Equipment item)
    {
        item = null;
        if (data == null || index < 0 || index >= data.inventory.Count || !IsUsableEquipment(data.inventory[index])) return false;
        item = JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(data.inventory[index]));
        return true;
    }

    // Inventory boundary for other teams. Granting does not roll rarity or spend coins.
    public int AddEquipment(Equipment item)
    {
        if (data == null || item == null || string.IsNullOrWhiteSpace(item.id) ||
            string.IsNullOrWhiteSpace(item.displayName) || !Enum.IsDefined(typeof(Rarity), item.rarity) ||
            item.atk < 0 || item.def < 0 || item.maxHp < 0 || item.spd < 0 || !Enum.IsDefined(typeof(EquipmentSlot), item.slot)) return -1;
        Equipment copy = JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(item));
        copy.instanceId=Guid.NewGuid().ToString("N");
        data.inventory.Add(copy);
        Save();
        RefreshUI();
        return data.inventory.Count - 1;
    }

    public long Coins => GetGold();
    public int AttackBonus => FinalATK - Mathf.Max(0, baseAtk);
    public int DefenseBonus => FinalDEF - Mathf.Max(0, baseDef);
    public WordRpg.Combat.CombatStats FinalStats => WordRpg.Combat.CombatStats.CalculateLoadout(
        baseAtk, baseDef, baseMaxHp, baseSpd, EnumerateLoadout());
    public int FinalATK => FinalStats.ATK;
    public int FinalDEF => FinalStats.DEF;
    public int FinalMaxHP => FinalStats.MaxHP;
    public int FinalSPD => FinalStats.SPD;
    // Backwards-compatible alias used by WordJudge.
    public int MaxHp => FinalMaxHP;
    public Equipment Equipped => GetEquipped(EquipmentSlot.Weapon);
    public IReadOnlyList<Equipment> Inventory => data.inventory;

    public event Action<Equipment> EquipmentChanged;
    public event Action<Equipment> AttackEffectRequested;

    private void Awake()
    {
        if(catalogAsset==null)catalogAsset=Resources.Load<WordRpg.EquipmentData.EquipmentCatalog>("Equipment/EquipmentCatalog");
        Load();
        RecoverPendingBossMaterials();
        RefreshPermanentStats();
        RefreshUI();
    }

    public void AddCoins(int amount)
    {
        if(amount>0)AddGold(amount,"LegacyAddCoins","legacy-credit:"+Guid.NewGuid().ToString("N"));
    }
    // Compatibility boundary for older callers. Combat now supplies contribution and transaction ID.
    public void RewardKill(bool perfect,int rewardOverride=-1)
        => AddGold(rewardOverride>=0?rewardOverride:Economy.NormalKillGold(perfect?1:0,1,1),"LegacyKill","legacy-kill:"+Guid.NewGuid().ToString("N"));

    // Hook a Unity UI Button to this method for a single pull.
    public void PullOne()
    {
        if (!presentationVisible || pullPresentationBusy || lastSuccessfulPullFrame == Time.frameCount) return;
        if (Economy.gachaPrice < 0)
        {
            ShowMessage("Invalid pull cost. No coins were spent.");
            return;
        }

        if (!ValidRate(rRate) || !ValidRate(srRate) || !ValidRate(ssrRate) ||
            Mathf.Abs(rRate + srRate + ssrRate - 100f) > 0.001f)
        {
            ShowMessage("R / SR / SSR の排出率は合計100%に設定してください。コインは消費されていません。");
            return;
        }

        if (catalogAsset == null && (equipmentCatalog == null || equipmentCatalog.Count == 0))
        {
            ShowMessage("Equipment catalog is not configured. No coins were spent.");
            return;
        }

        foreach (Rarity rarity in new[] { Rarity.R, Rarity.SR, Rarity.SSR })
        {
            if (GetRate(rarity) > 0f && !HasCatalogItem(rarity))
            {
                ShowMessage($"No {rarity} equipment is configured. No coins were spent.");
                return;
            }
        }

        if (!CanAfford(PullCost))
        {
            ShowMessage("コインが足りません。");
            return;
        }

        float roll = UnityEngine.Random.value * 100f;
        Rarity selectedRarity = roll < rRate ? Rarity.R
            : roll < rRate + srRate ? Rarity.SR
            : Rarity.SSR;

        List<EquipmentDefinition> candidates = new List<EquipmentDefinition>();
        foreach (EquipmentDefinition definition in DrawDefinitions())
        {
            if (definition != null && definition.rarity == selectedRarity && IsValidDefinition(definition))
                candidates.Add(definition);
        }

        // Resolve the item from the configured equipment catalog before changing the wallet.
        if (candidates.Count == 0)
        {
            ShowMessage($"No {selectedRarity} equipment is available. No coins were spent.");
            return;
        }

        EquipmentDefinition selectedDefinition = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        Equipment item = CreateEquipmentFromDefinition(selectedDefinition);
        lastSuccessfulPullFrame = Time.frameCount;
        // Lock before wallet/UI notifications. Currency, transaction and item share one save.
        pullPresentationBusy=true;UpdatePullButton();
        if(!TrySpendGoldAndGrant(PullCost,"Gacha","gacha:"+Guid.NewGuid().ToString("N"),item))
        {pullPresentationBusy=false;UpdatePullButton();return;}
        if(!presentationVisible){pullPresentationBusy=false;UpdatePullButton();return;}
        pendingPullResult = JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(item));
        if(resultImageRoot!=null)resultImageRoot.gameObject.SetActive(false);
        int presentationId = ++ActivePullPresentationId;
        pullPresentationBusy = true;
        UpdatePullButton();
        ShowMessage(useExternalPullPresentation ? "抽選演出中…" : "");
        PullPresentationStarted?.Invoke(presentationId);
        PullResultReady?.Invoke(JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(item)));
        if (presentationVisible && pendingPullResult != null && presentationId == ActivePullPresentationId)
        {
            if (useExternalPullPresentation && RouletteAnimationRequested != null)
                RouletteAnimationRequested.Invoke(presentationId, JsonUtility.FromJson<Equipment>(JsonUtility.ToJson(item)), item.rarity);
            else CompletePullPresentation(presentationId);
        }
    }

    public int GetEquippedIndex(EquipmentSlot slot)
    {
        if (data == null || !IsActiveSlot(slot) || data.equippedSlots == null || data.equippedSlots.Count <= (int)slot) return -1;
        int index = data.equippedSlots[(int)slot];
        return index >= 0 && index < data.inventory.Count && IsUsableEquipment(data.inventory[index]) && data.inventory[index].slot == slot ? index : -1;
    }
    public Equipment GetEquipped(EquipmentSlot slot)
    {
        int index = GetEquippedIndex(slot);
        return index >= 0 ? data.inventory[index] : null;
    }
    public bool IsEquipped(int index)
    {
        if (index < 0 || data == null || data.equippedSlots == null) return false;
        for (int slot = 0; slot < 6; slot++) if (GetEquippedIndex((EquipmentSlot)slot) == index) return true;
        return false;
    }
    private IEnumerable<Equipment> EnumerateLoadout(int replacement = -1, EquipmentSlot? remove = null)
    {
        Equipment candidate = replacement >= 0 && replacement < data.inventory.Count ? data.inventory[replacement] : null;
        for (int i = 0; i < 6; i++)
        {
            EquipmentSlot slot = (EquipmentSlot)i;
            if (!IsActiveSlot(slot)) continue; // Retain legacy shoe data without an active slot or stat bonus.
            Equipment item = remove == slot ? null : candidate != null && candidate.slot == slot ? candidate : GetEquipped(slot);
            if (IsUsableEquipment(item)) yield return item;
        }
    }
    public WordRpg.Combat.CombatStats PreviewEquip(int index)
    {
        if (!TryGetEquipment(index, out _)) return FinalStats;
        return WordRpg.Combat.CombatStats.CalculateLoadout(baseAtk, baseDef, baseMaxHp, baseSpd, EnumerateLoadout(index));
    }
    public WordRpg.Combat.CombatStats PreviewUnequip(EquipmentSlot slot)
        => WordRpg.Combat.CombatStats.CalculateLoadout(baseAtk, baseDef, baseMaxHp, baseSpd, EnumerateLoadout(-1, slot));
    public void Equip(int index)
    {
        if (!TryGetEquipment(index, out Equipment item)) return;
        Equip(index, item.slot);
    }
    public bool Equip(int index, EquipmentSlot slot)
    {
        if (!TryGetEquipment(index, out Equipment item) || item.slot != slot || !IsActiveSlot(slot)) return false;
        if (GetEquippedIndex(slot) == index) return true;
        data.equippedSlots[(int)slot] = index;
        CommitLoadout(slot);
        ShowMessage($"装備しました：{GetEquipmentName(item)}");
        return true;
    }
    public void Unequip() => Unequip(EquipmentSlot.Weapon);
    public void Unequip(EquipmentSlot slot)
    {
        if (GetEquippedIndex(slot) < 0) return;
        data.equippedSlots[(int)slot] = -1;
        CommitLoadout(slot);
        ShowMessage("装備を外しました。");
    }
    private void CommitLoadout(EquipmentSlot slot)
    {
        data.equippedIndex = GetEquippedIndex(EquipmentSlot.Weapon);
        RefreshPermanentStats();
        Save(); RefreshUI();
        // Existing magic listeners always receive the weapon, never an armor rarity.
        EquipmentChanged?.Invoke(Equipped);
        SlotEquipmentChanged?.Invoke(slot, GetEquipped(slot));
    }
    // Call after permanent base growth or future enhancement; previews never enter power history.
    public void RefreshPermanentStats()
    {
        try{WordRpg.Combat.PlayerPowerHistory.Observe(FinalStats,this);}
        catch(Exception exception){Debug.LogException(exception);} // Keep unreadable history intact; Boss entry will refuse to lock.
    }
    public string NecklaceEffectId => GetEquipped(EquipmentSlot.Necklace)?.specialEffectId ?? string.Empty;
    private IEnumerable<EquipmentDefinition> DrawDefinitions()
    {
        if(catalogAsset!=null){foreach(var entry in catalogAsset.DrawDefinitions())yield return entry;yield break;}
        if(equipmentCatalog!=null)foreach(var entry in equipmentCatalog)if(entry!=null && entry.rarity!=Rarity.N)yield return entry;
    }
    public Sprite GetCatalogIcon(Equipment item)
    {
        var entry=catalogAsset!=null?catalogAsset.Find(item):null;
        if(entry!=null)return entry.iconSprite!=null?entry.iconSprite:catalogAsset.placeholderIcon;
        if(item!=null && equipmentCatalog!=null)
            foreach(var legacy in equipmentCatalog)
                if(legacy!=null && legacy.id==item.id && legacy.rarity==item.rarity &&
                    (legacy.id=="SR_1"?EquipmentSlot.UpperBody:legacy.slot)==item.slot && legacy.icon!=null)return legacy.icon;
        return catalogAsset!=null?catalogAsset.placeholderIcon:null;
    }
    public Sprite GetEquippedSprite(Equipment item)
    {
        var entry=catalogAsset!=null?catalogAsset.Find(item):null;
        return entry!=null?entry.equippedSprite:null;
    }
    public static string RarityLabel(Rarity rarity)=>rarity==Rarity.N?"旧装備":rarity.ToString();
    private RectTransform resultImageRoot;
    private Image resultEquipmentImage;
    private void ConfigureResultImage()
    {
        if(RouletteDisplayRoot==null)return;
        Transform panel=RouletteDisplayRoot.parent;
        if(resultImageRoot==null)
        {
            var go=new GameObject("GachaResultImage",typeof(RectTransform),typeof(Image));
            go.layer=panel.gameObject.layer;go.transform.SetParent(panel,false);
            resultImageRoot=go.GetComponent<RectTransform>();
            resultImageRoot.anchorMin=resultImageRoot.anchorMax=resultImageRoot.pivot=new Vector2(0,1);
            resultImageRoot.anchoredPosition=new Vector2(32,-590);resultImageRoot.sizeDelta=new Vector2(112,112);
            go.GetComponent<Image>().color=new Color(.055f,.04f,.09f);go.GetComponent<Image>().raycastTarget=false;
            var icon=new GameObject("Equipment Icon",typeof(RectTransform),typeof(Image));
            icon.layer=go.layer;icon.transform.SetParent(go.transform,false);
            var rect=icon.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(10,10);rect.offsetMax=new Vector2(-10,-10);
            resultEquipmentImage=icon.GetComponent<Image>();resultEquipmentImage.raycastTarget=false;
            go.SetActive(false);
        }
        if(messageText!=null)
        {
            messageText.rectTransform.anchoredPosition=new Vector2(160,-590);
            messageText.rectTransform.sizeDelta=new Vector2(800,112);
        }
    }
    private void ShowResultImage(Equipment item)
    {
        if(resultImageRoot==null)return;
        resultImageRoot.gameObject.SetActive(true);
        WordRpg.EquipmentData.EquipmentImages.Set(resultEquipmentImage,GetCatalogIcon(item));
        WordRpg.EquipmentData.RarityVisualEffect.Bind(resultImageRoot,item.rarity,false).PlayAcquisition();
    }
    public static string SlotName(EquipmentSlot slot)
    {
        switch (slot) { case EquipmentSlot.Head: return "頭装備"; case EquipmentSlot.UpperBody: return "上半身";
            case EquipmentSlot.LowerBody: return "下半身"; case EquipmentSlot.Shoes: return "靴"; case EquipmentSlot.Necklace: return "首飾り"; default: return "武器"; }
    }
    public static string GetEquipmentName(Equipment item)
    {
        if (item == null) return "未装備";
        return item.displayName;
    }

    // Cosmetic systems can subscribe to these hooks without changing combat rules.
    public void RequestAttackEffect() => AttackEffectRequested?.Invoke(Equipped);

    // Optional UI helper: equip the item currently selected in the inventory list.
    public void EquipFirstItem() { if (data.inventory.Count > 0) Equip(0); }

    private static Equipment CreateEquipmentFromDefinition(EquipmentDefinition definition)
    {
        return new Equipment
        {
            id = definition.id,
            instanceId = Guid.NewGuid().ToString("N"),
            displayName = definition.displayName,
            rarity = definition.rarity,
            slot = definition.id == "SR_1" && definition.slot == EquipmentSlot.Weapon ? EquipmentSlot.UpperBody : definition.slot,
            specialEffectId = definition.specialEffectId,
            specialEffectDescription = definition.specialEffectDescription,
            atk = UnityEngine.Random.Range(definition.minAtk, definition.maxAtk + 1),
            def = UnityEngine.Random.Range(definition.minDef, definition.maxDef + 1),
            maxHp = UnityEngine.Random.Range(definition.minMaxHp, definition.maxMaxHp + 1),
            spd = UnityEngine.Random.Range(definition.minSpd, definition.maxSpd + 1),
            appearanceId = string.IsNullOrEmpty(definition.appearanceId) ? definition.id : definition.appearanceId,
            attackEffectId = string.IsNullOrEmpty(definition.attackEffectId) ? definition.id : definition.attackEffectId
        };
    }

    private float GetRate(Rarity rarity)
    {
        switch (rarity)
        {
            case Rarity.N: return 0f;
            case Rarity.R: return rRate;
            case Rarity.SR: return srRate;
            case Rarity.SSR: return ssrRate;
            default: return 0f;
        }
    }

    private bool HasCatalogItem(Rarity rarity)
    {
        foreach (EquipmentDefinition definition in DrawDefinitions())
            if (definition != null && definition.rarity == rarity && IsValidDefinition(definition))
                return true;
        return false;
    }

    private static bool IsValidDefinition(EquipmentDefinition definition)
    {
        return definition.rarity != Rarity.N && !string.IsNullOrWhiteSpace(definition.id) &&
               !string.IsNullOrWhiteSpace(definition.displayName) &&
               definition.minAtk >= 0 && definition.maxAtk >= definition.minAtk &&
               definition.minDef >= 0 && definition.maxDef >= definition.minDef &&
               definition.minMaxHp >= 0 && definition.maxMaxHp >= definition.minMaxHp &&
               definition.minSpd >= 0 && definition.maxSpd >= definition.minSpd && IsActiveSlot(definition.slot);
    }

    private static bool IsUsableEquipment(Equipment item) => item != null && !string.IsNullOrWhiteSpace(item.id) && !string.IsNullOrWhiteSpace(item.displayName) && Enum.IsDefined(typeof(EquipmentSlot), item.slot);

    private static bool ValidRate(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 100f;

    private void Load()
    {
        string json = PlayerPrefs.GetString(SaveKey, "");
        try { data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json); }
        catch (ArgumentException)
        {
            // Preserve the unreadable original before allowing a new local session.
            const string recoveryKey = SaveKey + ".UnreadableBackup";
            if (!PlayerPrefs.HasKey(recoveryKey)) PlayerPrefs.SetString(recoveryKey, json);
            PlayerPrefs.Save();
            Debug.LogWarning("装備データを読み込めませんでした。元データはバックアップに保持されています。");
            data = new SaveData();
        }
        if (data == null) data = new SaveData();
        if (data.inventory == null) data.inventory = new List<Equipment>();
        if (data.equippedIndex < -1 || data.equippedIndex >= data.inventory.Count) data.equippedIndex = -1;
        bool legacy = data.loadoutVersion < 1 || data.equippedSlots == null;
        if (legacy)
        {
            // The old catalog had one body armor but no slot metadata. Keep the item/index and stats.
            foreach (Equipment item in data.inventory) if (item != null && item.id == "SR_1" && item.slot == EquipmentSlot.Weapon) item.slot = EquipmentSlot.UpperBody;
            data.equippedSlots = new List<int> { -1, -1, -1, -1, -1, -1 };
            if (data.equippedIndex >= 0 && IsUsableEquipment(data.inventory[data.equippedIndex]))
                data.equippedSlots[(int)data.inventory[data.equippedIndex].slot] = data.equippedIndex;
        }
        while (data.equippedSlots.Count < 6) data.equippedSlots.Add(-1);
        var used = new HashSet<int>();
        for (int i = 0; i < 6; i++)
        {
            int index = data.equippedSlots[i];
            if (index < 0 || index >= data.inventory.Count || !IsUsableEquipment(data.inventory[index]) ||
                (int)data.inventory[index].slot != i || !used.Add(index)) data.equippedSlots[i] = -1;
        }
        data.loadoutVersion = 1;
        data.equippedIndex = GetEquippedIndex(EquipmentSlot.Weapon);
        foreach(var item in data.inventory)
        {
            if(item==null || item.balanceVersion>=1)continue;
            var definition=catalogAsset!=null ? catalogAsset.Find(item) : null;
            if(definition==null)continue;
            item.atk=definition.atk;item.def=definition.def;item.maxHp=definition.hp;item.spd=definition.spd;
            item.enhancementLevel=Mathf.Max(0,item.enhancementLevel);item.balanceVersion=1;
        }
        if(!string.IsNullOrEmpty(json) && !PlayerPrefs.HasKey(SaveKey+".BeforeEconomyV1"))
        {PlayerPrefs.SetString(SaveKey+".BeforeEconomyV1",json);PlayerPrefs.Save();}
        if(!string.IsNullOrEmpty(json) && !PlayerPrefs.HasKey(SaveKey+".BeforeEquipmentV1"))
        {PlayerPrefs.SetString(SaveKey+".BeforeEquipmentV1",json);PlayerPrefs.Save();}
        if(!string.IsNullOrEmpty(json) && !PlayerPrefs.HasKey(SaveKey+".BeforeBigMapMaterialsV2"))
        {PlayerPrefs.SetString(SaveKey+".BeforeBigMapMaterialsV2",json);PlayerPrefs.Save();}
        InitializeEconomySave();
        Save(); // Additive migration never reorders or removes inventory.

    }

    private void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void RefreshUI()
    {
        if (coinText != null) coinText.text = $"コイン：{data.coins}";
        if (pullButtonText != null) pullButtonText.text = $"1回ひく（{PullCost}コイン）";
        if (!standaloneGachaView && playerStatsText != null)
            playerStatsText.text = $"ATK {FinalATK}   DEF {FinalDEF}   Max HP {FinalMaxHP}   SPD {FinalSPD}";
        if (!standaloneGachaView && inventoryText != null)
        {
            var lines = new List<string>();
            for (int i = 0; i < data.inventory.Count; i++)
            {
                Equipment item = data.inventory[i];
                if (!IsUsableEquipment(item)) continue; // Preserve saved indices; do not compact the inventory.
                string marker = IsEquipped(i) ? " [装備中]" : "";
                lines.Add($"{i + 1}. [{RarityLabel(item.rarity)}] {GetEquipmentName(item)} ATK+{item.atk} DEF+{item.def} HP+{item.maxHp}{marker}");
            }
            inventoryText.text = string.Join("\n", lines);
        }
        if (!standaloneGachaView) RebuildInventoryButtons();
        InventoryChanged?.Invoke();
    }

    private void RebuildInventoryButtons()
    {
        if (inventoryRoot == null) return;
        for (int i = inventoryRoot.childCount - 1; i >= 0; i--)
        {
            GameObject child = inventoryRoot.GetChild(i).gameObject;
            if (Application.isPlaying) { child.SetActive(false); Destroy(child); }
            else DestroyImmediate(child);
        }

        for (int i = 0; i < data.inventory.Count; i++)
        {
            int itemIndex = i;
            Equipment item = data.inventory[i];
                if (!IsUsableEquipment(item)) continue; // Preserve saved indices; do not compact the inventory.
            GameObject row = new GameObject($"Equipment_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            row.transform.SetParent(inventoryRoot, false);
            RectTransform rowRect = (RectTransform)row.transform;
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.sizeDelta = new Vector2(0f, inventoryRowHeight);
            rowRect.anchoredPosition = new Vector2(0f, -inventoryRowHeight * i);

            Image image = row.GetComponent<Image>();
            image.color = IsEquipped(itemIndex)
                ? new Color(0.24f, 0.43f, 0.30f, 0.95f)
                : new Color(0.17f, 0.1f, 0.3f, 1f);
            Button button = row.GetComponent<Button>();
            button.onClick.AddListener(() => Equip(itemIndex));
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Outline border = row.AddComponent<Outline>();
            border.effectDistance = new Vector2(2f,-2f);
            border.effectColor = new Color(0.65f,0.5f,0.85f);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(row.transform, false);
            RectTransform labelRect = (RectTransform)labelObject.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 2f);
            labelRect.offsetMax = new Vector2(-8f, -2f);
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.text = $"{(IsEquipped(itemIndex) ? "[装備中] " : "[装備する] ")}[{RarityLabel(item.rarity)}] {GetEquipmentName(item)}\nATK+{item.atk}  DEF+{item.def}  MaxHP+{item.maxHp}";
            TMP_FontAsset font = uiFont != null ? uiFont : TMP_Settings.defaultFontAsset;
            if (font != null) label.font = font;
            OpeningManager.SupportJapanese(label);
            label.fontSize = 18f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 18f;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
        }
        inventoryRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, data.inventory.Count * inventoryRowHeight);
    }

    private void ShowMessage(string message)
    {
        if (messageText != null) messageText.text = message;
    }
}
