using UnityEngine;
namespace WordRpg.EquipmentData
{
    [CreateAssetMenu(menuName="Word RPG/Equipment/Rarity Visual Settings")]
    public sealed class RarityVisualSettings : ScriptableObject
    {
        public Color rColor=new Color(.25f,.55f,1);
        public Color srColor=new Color(.7f,.35f,.95f);
        public Color ssrColor=new Color(1,.77f,.22f);
        [Range(0,1)] public float srGlowIntensity=.28f;
        [Range(0,1)] public float ssrGlowIntensity=.7f;
        [Min(.1f)] public float breathSpeed=.6f;
        [Min(.1f)] public float goldFlowSpeed=.16f;
        [Min(1)] public float borderWidth=2;
        [Min(1)] public float pixelSize=3;
        [Range(0,32)] public int resultParticleCount=16;
        [Range(0,8)] public int compactParticleCount=3;
        [Range(0,40)] public int burstParticleCount=24;
        [Min(.1f)] public float particleLifetime=2.4f;
        [Min(0)] public float floatDistance=12;
        [Min(.1f)] public float burstDuration=.9f;
    }
}
