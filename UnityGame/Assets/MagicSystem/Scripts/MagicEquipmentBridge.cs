using UnityEngine;

namespace WordRpg.Magic
{
    /// <summary>Equipment adapter. Future inventory/Boss code can call ApplyEquipment directly.</summary>
    [RequireComponent(typeof(PlayerAttack))]
    public class MagicEquipmentBridge : MonoBehaviour
    {
        public GachaSystem equipmentSource;
        public MagicVisualProfile[] profiles;
        public Vector3 staffOffset = new Vector3(0.65f, -0.4f, 0f);
        public Transform StaffAnchor { get; private set; }
        public Transform MagicSpawnPoint { get; private set; }
        private PlayerAttack caster;
        private SpriteRenderer staff;

        private void Awake()
        {
            caster = GetComponent<PlayerAttack>();
            // Keep charge behind the unchanged character, but in the same world sorting group.
            var group = GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            var body = GetComponent<SpriteRenderer>();
            if (body != null) { group.sortingLayerID = body.sortingLayerID; group.sortingOrder = body.sortingOrder; }
            GameObject anchor = new GameObject("StaffAnchor");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = staffOffset;
            StaffAnchor = anchor.transform;
            GameObject spawn = new GameObject("MagicSpawnPoint");
            spawn.transform.SetParent(StaffAnchor, false);
            MagicSpawnPoint = spawn.transform;
            caster.magicSpawnPoint = MagicSpawnPoint;
            GameObject weapon = new GameObject("Equipped Pixel Staff");
            weapon.transform.SetParent(StaffAnchor, false);
            staff = weapon.AddComponent<SpriteRenderer>();
            SpriteRenderer character = GetComponent<SpriteRenderer>();
            staff.sortingOrder = character != null ? character.sortingOrder + 1 : 8;
        }

        private void OnEnable()
        {
            if (equipmentSource != null) equipmentSource.EquipmentChanged += HandleEquipment;
            RefreshEquipment();
        }

        private void Start() => RefreshEquipment();

        private void OnDisable()
        {
            if (equipmentSource != null) equipmentSource.EquipmentChanged -= HandleEquipment;
        }

        public void RefreshEquipment()
        {
            if (caster == null || equipmentSource == null || !equipmentSource.IsInitialized) return;
            HandleEquipment(equipmentSource.Equipped);
        }

        private void HandleEquipment(GachaSystem.Equipment item)
        {
            MagicEquipmentData data = new MagicEquipmentData
            {
                equipmentId = item != null ? item.id : "",
                element = MagicElement.Fire,
                rarity = item != null ? (MagicRarity)item.rarity : MagicRarity.N,
                attack = equipmentSource != null ? equipmentSource.FinalATK : 25
            };
            // Preserve old save fields. New teams may encode a stable element/profile ID here.
            if (item != null && !string.IsNullOrEmpty(item.attackEffectId))
            {
                string[] parts = item.attackEffectId.Split('/');
                if (parts.Length == 3 && parts[0] == "Magic" &&
                    System.Enum.TryParse(parts[1], out MagicElement element)) data.element = element;
            }
            ApplyEquipment(data);
            // Only the independent staff sprite is replaced; the spell profile and combat stay unchanged.
            Sprite configured=equipmentSource!=null?equipmentSource.GetEquippedSprite(item):null;
            if(configured!=null && staff!=null)
            {
                Sprite previous=staff.sprite;
                float ratio=previous!=null && configured.bounds.size.y>0?previous.bounds.size.y/configured.bounds.size.y:1f;
                staff.sprite=configured;staff.transform.localScale*=ratio;
            }
        }

        public bool ApplyEquipment(MagicEquipmentData equipment)
        {
            if (profiles == null) return false;
            foreach (MagicVisualProfile profile in profiles)
            {
                if (profile == null || profile.settings.element != equipment.element ||
                    profile.settings.rarity != equipment.rarity) continue;
                caster.ConfigureMagic(profile);
                staff.sprite = profile.settings.staffSprite;
                StaffAnchor.localPosition = staffOffset;
                staff.transform.localPosition = Vector3.zero;
                MagicSpawnPoint.localPosition = profile.settings.crystalOffset;
                staff.transform.localScale = Vector3.one * (100f / Mathf.Max(1, profile.settings.logicalPixelsPerUnit));
                return true;
            }
            // Unsupported elements are intentionally left to the next art-confirmed phase.
            return false;
        }
    }
}
