using System;
using UnityEngine;

namespace WordRpg.EquipmentData
{
    public enum EquipmentRarity { R=1, SR=2, SSR=3 }
    public enum EquipmentPart { Weapon=0, Head=1, UpperBody=2, LowerBody=3, Necklace=5 }
    [CreateAssetMenu(menuName="Word RPG/Equipment/Equipment Definition")]
    public sealed class EquipmentAsset : ScriptableObject
    {
        [Tooltip("Stable save ID. Do not rename after this item has been granted to players.")]
        public string equipmentId;
        public string equipmentName;
        public EquipmentPart slot;
        public EquipmentRarity rarity;
        public Sprite iconSprite;
        public Sprite equippedSprite;
        [Tooltip("Unconfigured placeholders stay outside the draw pool.")] public bool availableInGacha;
        [Min(0),InspectorName("ATK")] public int atk;
        [Min(0)] public int maxAtk;
        [Min(0),InspectorName("DEF")] public int def;
        [Min(0)] public int maxDef;
        [Min(0),InspectorName("HP")] public int hp;
        [Min(0)] public int maxHP;
        [Min(0),InspectorName("SPD")] public int spd;
        [Min(0)] public int maxSpd;
        public string appearanceId;
        public string attackEffectId;
        public string specialEffectId;
        [TextArea] public string specialEffectDescription;
        public GachaSystem.EquipmentDefinition ToDefinition()
        {
            return new GachaSystem.EquipmentDefinition {
                id=equipmentId,displayName=equipmentName,slot=(GachaSystem.EquipmentSlot)slot,rarity=(GachaSystem.Rarity)rarity,
                icon=iconSprite,equippedSprite=equippedSprite,
                minAtk=atk,maxAtk=maxAtk,minDef=def,maxDef=maxDef,minMaxHp=hp,maxMaxHp=maxHP,minSpd=spd,maxSpd=maxSpd,
                appearanceId=appearanceId,attackEffectId=attackEffectId,specialEffectId=specialEffectId,specialEffectDescription=specialEffectDescription
            };
        }
    }
}
