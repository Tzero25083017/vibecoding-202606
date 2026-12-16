using System;
using UnityEngine;

namespace WordRpg.Magic
{
    public enum MagicElement { Fire, Water, Thunder, Wind, Dark, Holy }
    public enum MagicRarity { N, R, SR, SSR }
    public enum MagicVisualStage { Charge, Flight, Impact }

    [Serializable]
    public struct MagicEquipmentData
    {
        public string equipmentId;
        public MagicElement element;
        public MagicRarity rarity;
        public int attack;
    }

    [Serializable]
    public struct MagicVisualSettings
    {
        public MagicElement element;
        public MagicRarity rarity;
        public Sprite staffSprite;
        public Vector3 crystalOffset;
        public Sprite coreSprite;
        public Sprite[] impactFrames;
        public GameObject effectPrefab;
        [Range(24, 128)] public int canvasSize;
        [Min(1f)] public float logicalPixelsPerUnit;
        [Range(1f, 30f)] public float framesPerSecond;
        [Range(1, 128)] public int particleCount;
        [Range(0, 4)] public int ringCount;
        [Range(0, 4)] public int trailLayers;
        [Range(1, 40)] public int trailLength;
        [Min(0f)] public float rotationSpeed;
        [Min(0f)] public float sizeMultiplier;
        [Min(0f)] public float impactLifetime;
        [Range(0, 4)] public int shockwaveLayers;
        [Min(0f)] public float shakeStrength;
        [Min(0f)] public float shakeDuration;
        public Color32 outline;
        public Color32 red;
        public Color32 orange;
        public Color32 yellow;
        public Color32 highlight;
        public AudioClip flightSound;
        public AudioClip impactSound;
    }

    [CreateAssetMenu(menuName = "Word RPG/Magic Visual Profile")]
    public class MagicVisualProfile : ScriptableObject
    {
        public string profileId;
        public MagicVisualSettings settings;
    }
}
