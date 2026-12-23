using System;
using System.Collections.Generic;
using UnityEngine;
namespace WordRpg.Combat
{
    public static class PlayerPowerHistory
    {
        [Serializable] public sealed class Loadout
        {
            public int atk,def,maxHP,spd;
            public List<GachaSystem.Equipment> equipment = new List<GachaSystem.Equipment>();
        }
        [Serializable] public sealed class Peak
        {
            public int version=1;
            public double highestATK,highestEffectiveHP;
            public Loadout attackLoadout,effectiveHPLoadout;
        }
        private const string Key="WordBeatQuest.PlayerPower.v1";
        public static Peak Read()
        {
            if(!PlayerPrefs.HasKey(Key))return new Peak();
            var value=JsonUtility.FromJson<Peak>(PlayerPrefs.GetString(Key));
            if(value==null)throw new InvalidOperationException("Invalid player power save; original retained.");
            return value;
        }
        public static Peak Observe(CombatStats stats,GachaSystem owner)
        {
            var peak=Read(); double effective=stats.MaxHP*(1+stats.DEF/100.0);
            if(stats.ATK<=peak.highestATK && effective<=peak.highestEffectiveHP)return peak;
            var snapshot=new Loadout{atk=stats.ATK,def=stats.DEF,maxHP=stats.MaxHP,spd=stats.SPD};
            if(owner!=null)foreach(GachaSystem.EquipmentSlot slot in Enum.GetValues(typeof(GachaSystem.EquipmentSlot)))
                if(GachaSystem.IsActiveSlot(slot) && owner.GetEquipped(slot)!=null)
                    snapshot.equipment.Add(JsonUtility.FromJson<GachaSystem.Equipment>(JsonUtility.ToJson(owner.GetEquipped(slot))));
            if(stats.ATK>peak.highestATK){peak.highestATK=stats.ATK;peak.attackLoadout=snapshot;}
            if(effective>peak.highestEffectiveHP){peak.highestEffectiveHP=effective;peak.effectiveHPLoadout=snapshot;}
            PlayerPrefs.SetString(Key,JsonUtility.ToJson(peak));PlayerPrefs.Save();return peak;
        }
    }
}
