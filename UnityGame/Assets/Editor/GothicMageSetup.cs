using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using WordRpg.Presentation;

public static class GothicMageSetup
{
    const string Root="Assets/Animations/Player/GothicMage";
    [MenuItem("Tools/Player/Install Gothic Mage")]
    public static void Install()
    {
        var currentScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var existingGame=UnityEngine.Object.FindAnyObjectByType<WordJudge>(FindObjectsInactive.Include);
        Transform partial=existingGame!=null && existingGame.playerAttack!=null?existingGame.playerAttack.transform.Find("GothicMageVisual"):null;
        bool repairingOwnPartial=currentScene.path=="Assets/Scenes/SampleScene.unity" && partial!=null && partial.GetComponent<SpriteRenderer>()==null;
        if(EditorApplication.isPlaying || (currentScene.isDirty && !repairingOwnPartial))
            throw new InvalidOperationException("Save scene and exit Play Mode before installing character assets.");
        Directory.CreateDirectory(Root);AssetDatabase.Refresh();
        foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Sprites/Player/GothicMage"}))
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=50;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.npotScale=TextureImporterNPOTScale.None;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(.5f,36f/256f);
            importer.SetTextureSettings(settings);importer.SaveAndReimport();
        }
        var data=AssetDatabase.LoadAssetAtPath<GothicMageAnimationSet>(Root+"/GothicMage.asset");
        if(data==null){data=ScriptableObject.CreateInstance<GothicMageAnimationSet>();AssetDatabase.CreateAsset(data,Root+"/GothicMage.asset");}
        string[] names={"Idle","Charge","Cast","Hit","Death"};int[] counts={4,6,6,4,6};float[] fps={6,12,12,12,10};
        Sprite[][] sprites=new Sprite[5][];
        for(int i=0;i<names.Length;i++)sprites[i]=Enumerable.Range(1,counts[i]).Select(n=>AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/Player/GothicMage/{names[i]}/{names[i]}_{n:00}.png")).ToArray();
        if(sprites.Any(group=>group.Any(sprite=>sprite==null)))throw new Exception("Missing extracted frame");
        data.idle=sprites[0];data.charge=sprites[1];data.cast=sprites[2];data.hit=sprites[3];data.death=sprites[4];
        data.idleHands=Enumerable.Repeat(new Vector2(148,190),4).ToArray();
        data.chargeHands=new[]{new Vector2(148,191),new Vector2(148,191),new Vector2(154,191),new Vector2(152,174),new Vector2(156,171),new Vector2(146,191)};
        data.castHands=new[]{new Vector2(148,190),new Vector2(144,191),new Vector2(163,176),new Vector2(162,178),new Vector2(148,191),new Vector2(148,191)};
        data.hitHands=new[]{new Vector2(157,186),new Vector2(150,190),new Vector2(157,191),new Vector2(148,191)};
        EditorUtility.SetDirty(data);
        string controllerPath=Root+"/GothicMage.controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        var machine=controller.layers[0].stateMachine;
        for(int i=0;i<names.Length;i++)
        {
            string path=Root+"/"+names[i]+".anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(clip==null){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}clip.frameRate=fps[i];
            var keys=new ObjectReferenceKeyframe[counts[i]+1];
            for(int j=0;j<keys.Length;j++)keys[j]=new ObjectReferenceKeyframe{time=j/fps[i],value=sprites[i][j==counts[i]?(i==0?0:j-1):j]};
            AnimationUtility.SetObjectReferenceCurve(clip,new EditorCurveBinding{path="GothicMageVisual",type=typeof(SpriteRenderer),propertyName="m_Sprite"},keys);
            var clipSettings=AnimationUtility.GetAnimationClipSettings(clip);clipSettings.loopTime=i==0;AnimationUtility.SetAnimationClipSettings(clip,clipSettings);EditorUtility.SetDirty(clip);
            var state=machine.states.Select(x=>x.state).FirstOrDefault(x=>x.name==names[i])??machine.AddState(names[i]);state.motion=clip;if(i==0)machine.defaultState=state;
        }
        EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();
        var scene=currentScene.path=="Assets/Scenes/SampleScene.unity"?currentScene:EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var game=UnityEngine.Object.FindAnyObjectByType<WordJudge>(FindObjectsInactive.Include);
        var caster=game.playerAttack;var player=caster.gameObject;
        var old=player.GetComponent<SpriteRenderer>();old.enabled=false;old.sprite=null;EditorUtility.SetDirty(old);
        Transform visual=player.transform.Find("GothicMageVisual");if(visual==null){var child=new GameObject("GothicMageVisual");child.transform.SetParent(player.transform,false);visual=child.transform;}
        visual.localPosition=new Vector3(0,-1.45f,0);visual.localScale=Vector3.one;
        var body=visual.GetComponent<SpriteRenderer>();if(body==null)body=visual.gameObject.AddComponent<SpriteRenderer>();
        body.sprite=data.idle[0];body.sortingLayerID=old.sortingLayerID;body.sortingOrder=old.sortingOrder;body.color=Color.white;
        var animator=player.GetComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
        var presentation=player.GetComponent<GothicMagePresentation>();if(presentation==null)presentation=player.AddComponent<GothicMagePresentation>();
        presentation.animations=data;presentation.body=body;presentation.characterAnimator=animator;presentation.caster=caster;presentation.battle=game;
        presentation.equipmentBridge=player.GetComponent<WordRpg.Magic.MagicEquipmentBridge>();presentation.resultPanel=game.resultUI;
        caster.characterPresentation=presentation;
        EditorUtility.SetDirty(player);EditorUtility.SetDirty(presentation);EditorUtility.SetDirty(caster);EditorUtility.SetDirty(animator);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("GOTHIC MAGE INSTALLED: 26 frames, foot pivot, existing Animator rebound, legacy root renderer disabled; combat references preserved.");
    }
}
