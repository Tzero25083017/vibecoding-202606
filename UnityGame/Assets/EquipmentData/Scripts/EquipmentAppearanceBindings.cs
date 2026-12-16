using System;
using UnityEngine;
namespace WordRpg.EquipmentData
{
    /// <summary>Optional binding to existing split clothing renderers. Never creates or replaces a character body.</summary>
    public sealed class EquipmentAppearanceBindings : MonoBehaviour
    {
        [Serializable] public class Binding { public EquipmentPart slot; public SpriteRenderer target; }
        public GachaSystem equipmentSource;
        public Binding[] bindings=new Binding[0];
        private void OnEnable(){if(equipmentSource!=null)equipmentSource.SlotEquipmentChanged+=Changed;Refresh();}
        private void Start()=>Refresh();
        private void OnDisable(){if(equipmentSource!=null)equipmentSource.SlotEquipmentChanged-=Changed;}
        private void Changed(GachaSystem.EquipmentSlot slot,GachaSystem.Equipment item)=>Refresh();
        public void Refresh()
        {
            if(equipmentSource==null || !equipmentSource.IsInitialized)return;
            foreach(var binding in bindings)
            {
                if(binding==null || binding.target==null || binding.slot==EquipmentPart.Weapon)continue;
                var item=equipmentSource.GetEquipped((GachaSystem.EquipmentSlot)binding.slot);
                var sprite=equipmentSource.GetEquippedSprite(item);
                binding.target.sprite=sprite;binding.target.enabled=sprite!=null;
            }
        }
    }
}
