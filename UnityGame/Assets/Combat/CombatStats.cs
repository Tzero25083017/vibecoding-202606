using System;

namespace WordRpg.Combat
{
    /// <summary>Immutable combat-time values; no inventory, UI or persistence ownership.</summary>
    public readonly struct CombatStats
    {
        public int ATK { get; }
        public int DEF { get; }
        public int MaxHP { get; }
        public int SPD { get; }
        public CombatStats(int atk, int def, int maxHP, int spd)
        {
            ATK = Math.Max(0, atk); DEF = Math.Max(0, def);
            MaxHP = Math.Max(1, maxHP); SPD = Math.Max(0, spd);
        }
        public static double EnhancementMultiplier(int level) => 1+Math.Max(0,level)*.1;
        public static int[] EquipmentBonuses(GachaSystem.Equipment item,int? level=null)
        {
            if(item==null)return new int[4];
            double multiplier=EnhancementMultiplier(level ?? item.enhancementLevel);
            return new[]{Round(Math.Max(0,item.atk)*multiplier),Round(Math.Max(0,item.def)*multiplier),
                Round(Math.Max(0,item.maxHp)*multiplier),Round(Math.Max(0,item.spd)*multiplier)};
        }
        public static int Round(double value) => (int)Math.Min(int.MaxValue,Math.Max(0,Math.Round(value,MidpointRounding.AwayFromZero)));
        public static CombatStats Calculate(int atk,int def,int hp,int spd,GachaSystem.Equipment item)
            => CalculateLoadout(atk,def,hp,spd,new[]{item});
        public static CombatStats CalculateLoadout(int atk,int def,int hp,int spd,
            System.Collections.Generic.IEnumerable<GachaSystem.Equipment> equipment)
        {
            double a=atk,d=def,h=hp,s=spd;
            if(equipment!=null)foreach(var item in equipment)
            {
                if(item==null)continue;
                double multiplier=EnhancementMultiplier(item.enhancementLevel);
                a+=Math.Max(0,item.atk)*multiplier;d+=Math.Max(0,item.def)*multiplier;
                h+=Math.Max(0,item.maxHp)*multiplier;s+=Math.Max(0,item.spd)*multiplier;
            }
            return new CombatStats(Round(a),Round(d),Round(h),Round(s));
        }
        public static double Damage(double attack,double defense)
            => Math.Max(1,Math.Round(Math.Max(0,attack)*100/(100+Math.Max(0,defense)),MidpointRounding.AwayFromZero));
        public static int DamageAfterDefense(int attack,int defense) => Round(Damage(attack,defense));
    }
}
