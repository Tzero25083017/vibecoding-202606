using System.Collections.Generic;
using UnityEngine;
namespace WordRpg.EquipmentData
{
    [CreateAssetMenu(menuName="Word RPG/Equipment/Catalog")]
    public sealed class EquipmentCatalog : ScriptableObject
    {
        public Sprite placeholderIcon;
        public List<EquipmentAsset> equipment = new List<EquipmentAsset>();
        public IEnumerable<GachaSystem.EquipmentDefinition> DrawDefinitions()
        {
            var ids=new HashSet<string>();
            foreach(var item in equipment)
            {
                if(item==null || !item.availableInGacha || string.IsNullOrWhiteSpace(item.equipmentId) || !ids.Add(item.equipmentId))continue;
                var definition=item.ToDefinition();
                if(definition.rarity!=GachaSystem.Rarity.N && GachaSystem.IsActiveSlot(definition.slot))yield return definition;
            }
        }
        public EquipmentAsset Find(GachaSystem.Equipment item)
        {
            if(item==null)return null;
            foreach(var entry in equipment)
                if(entry!=null && entry.equipmentId==item.id && (int)entry.slot==(int)item.slot && (int)entry.rarity==(int)item.rarity)return entry;
            return null;
        }
    }
}
