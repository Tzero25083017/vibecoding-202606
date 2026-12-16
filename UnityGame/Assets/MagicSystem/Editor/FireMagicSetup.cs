using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WordRpg.Magic;

public static class FireMagicSetup
{
    private const string Root = "Assets/MagicSystem";

    [MenuItem("Tools/Magic/Build Fire Assets")]
    public static void BuildAssets()
    {
        string[] images = AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Sprites" });
        foreach (string guid in images)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            if (path.Contains("Fire_Impact_"))
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
                var frames = new SpriteMetaData[8];
                for (int i = 0; i < frames.Length; i++)
                {
                    frames[i] = new SpriteMetaData
                    {
                        name = "Impact_" + i,
                        rect = new Rect((i % 4) * 64, (1 - i / 4) * 64, 64, 64),
                        pivot = Vector2.one * 0.5f,
                        alignment = (int)SpriteAlignment.Center
                    };
                }
#pragma warning disable CS0618
                importer.spritesheet = frames;
#pragma warning restore CS0618
            }
            else importer.spriteImportMode = SpriteImportMode.Single;
            if (path.Contains("/Staffs/"))
            {
                TextureImporterSettings textureSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(textureSettings);
                textureSettings.spriteAlignment = (int)SpriteAlignment.Custom;
                textureSettings.spritePivot = new Vector2(0.5f, 14f / 48f);
                importer.SetTextureSettings(textureSettings);
            }
            var platform = importer.GetDefaultPlatformTextureSettings();
            platform.textureCompression = TextureImporterCompression.Uncompressed;
            platform.maxTextureSize = 512;
            importer.SetPlatformTextureSettings(platform);
            importer.SaveAndReimport();
        }

        const string prefabPath = Root + "/Prefabs/PixelMagicEffect.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            GameObject temporary = new GameObject("Pixel Magic Effect");
            temporary.AddComponent<PixelMagicEffect>();
            prefab = PrefabUtility.SaveAsPrefabAsset(temporary, prefabPath);
            UnityEngine.Object.DestroyImmediate(temporary);
        }

        for (int tier = 0; tier < 4; tier++)
        {
            string rarity = ((MagicRarity)tier).ToString();
            string profilePath = Root + "/Data/Fire_" + rarity + ".asset";
            MagicVisualProfile profile = AssetDatabase.LoadAssetAtPath<MagicVisualProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<MagicVisualProfile>();
                profile.profileId = "Magic/Fire/" + rarity;
                profile.settings = new MagicVisualSettings
                {
                    element = MagicElement.Fire,
                    rarity = (MagicRarity)tier,
                    crystalOffset = new Vector3(0.25f, 1f, 0f),
                    canvasSize = 48 + 16 * tier,
                    logicalPixelsPerUnit = 24,
                    framesPerSecond = 12,
                    particleCount = 8 << tier,
                    ringCount = tier,
                    trailLayers = tier < 2 ? 1 : tier,
                    trailLength = 7 + 7 * tier,
                    rotationSpeed = 0.8f + tier * 0.35f,
                    sizeMultiplier = 1f + 0.2f * tier,
                    impactLifetime = 0.25f,
                    shockwaveLayers = tier == 0 ? 0 : tier,
                    shakeStrength = tier < 2 ? 0 : (tier - 1) / 24f,
                    shakeDuration = 0.12f,
                    outline = new Color32(48,18,25,255),
                    red = new Color32(193,39,39,255),
                    orange = new Color32(247,100,27,255),
                    yellow = new Color32(255,196,62,255),
                    highlight = new Color32(255,240,169,255)
                };
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            MagicVisualSettings settings = profile.settings;
            settings.effectPrefab = prefab;
            settings.staffSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Sprites/Staffs/Fire_Staff_" + rarity + ".png");
            settings.coreSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Sprites/Fire/Fire_Core_" + rarity + ".png");
            settings.impactFrames = AssetDatabase.LoadAllAssetsAtPath(Root + "/Sprites/Fire/Fire_Impact_" + rarity + ".png")
                .OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
            if (settings.impactFrames.Length != 8) throw new Exception("Expected 8 impact frames for " + rarity);
            profile.settings = settings;
            EditorUtility.SetDirty(profile);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("FIRE ASSETS BUILT: 4 profiles, 1 shared prefab, Point / no compression / PPU 100.");
    }

    public static void BuildAndExit()
    {
        BuildAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        foreach (PlayerAttack caster in UnityEngine.Object.FindObjectsByType<PlayerAttack>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SpriteRenderer renderer = caster.GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sprite != null)
                Debug.Log("PIXEL AUDIT " + caster.name + " rect=" + renderer.sprite.rect.size +
                    " PPU=" + renderer.sprite.pixelsPerUnit + " scale=" + caster.transform.lossyScale);
        }
        Debug.Log("PIPELINE AUDIT " + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "Built-in"));
        EditorApplication.Exit(0);
    }
}
