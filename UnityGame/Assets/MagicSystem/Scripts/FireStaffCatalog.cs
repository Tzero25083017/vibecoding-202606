using System;
using UnityEngine;

namespace WordRpg.Magic
{
    public static class FireStaffCatalog
    {
        // This factory never grants equipment or spends coins.
        public static GachaSystem.Equipment Create(MagicRarity rarity, int atk, int def, int maxHp)
        {
            if (!Enum.IsDefined(typeof(MagicRarity), rarity) || atk < 0 || def < 0 || maxHp < 0)
                throw new ArgumentOutOfRangeException(nameof(rarity));
            return new GachaSystem.Equipment
            {
                id = "staff.fire." + rarity.ToString().ToLowerInvariant(),
                displayName = "炎の杖",
                rarity = (GachaSystem.Rarity)rarity,
                atk = atk,
                def = def,
                maxHp = maxHp,
                appearanceId = "Staff/Fire/" + rarity,
                attackEffectId = "Magic/Fire/" + rarity
            };
        }
    }
}
