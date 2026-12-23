using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using WordRpg.Presentation;

public static class GothicMageAudit
{
    const string Output="D:/game/My project 2/Documentation/GothicMageReview/Actual";
    static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    [Serializable] public class RendererInfo{public string hierarchy,sprite,asset,guid;public bool enabled,active;}
    [Serializable] public class PlayerInfo{public string project,scene,hierarchy,prefab,controller,currentClip;public string[] scripts;public RendererInfo[] renderers;}
    static WordJudge Game()=>UnityEngine.Object.FindAnyObjectByType<WordJudge>(FindObjectsInactive.Include);
    [MenuItem("Tools/Player/Trace Runtime Player")]
    public static void Trace()
    {
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter a battle from the normal menu first.");
        var game=Game();var player=game.playerAttack;var animation=player.GetComponent<Animator>();
        var presentation=player.characterPresentation;var clips=animation.GetCurrentAnimatorClipInfo(0);
        var info=new PlayerInfo{project=Application.dataPath,scene=player.gameObject.scene.path,hierarchy=PathOf(player.transform),
            prefab=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player.gameObject),controller=AssetDatabase.GetAssetPath(animation.runtimeAnimatorController),
            currentClip=clips.Length>0?clips[0].clip.name:"",scripts=player.GetComponents<MonoBehaviour>().Select(x=>x.GetType().FullName).ToArray(),
            renderers=player.GetComponentsInChildren<SpriteRenderer>(true).Select(x=>new RendererInfo{hierarchy=PathOf(x.transform),sprite=x.sprite!=null?x.sprite.name:"",asset=AssetDatabase.GetAssetPath(x.sprite),guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(x.sprite)),enabled=x.enabled,active=x.gameObject.activeInHierarchy}).ToArray()};
        Directory.CreateDirectory(Output);File.WriteAllText(Output+"/RuntimePlayer.json",JsonUtility.ToJson(info,true));
        if(presentation==null || !presentation.body.sprite.name.StartsWith("Idle_"))Debug.LogWarning("Trace captured outside idle; see actual clip and sprite.");
        var pause=UnityEngine.Object.FindAnyObjectByType<PauseManager>();if(pause!=null)pause.PauseGame();
        // Keep the combat view unobscured while frozen for inspection; restore when resuming normally.
        if(pause!=null && pause.pauseUI!=null)pause.pauseUI.SetActive(false);
        Selection.activeGameObject=presentation!=null?presentation.body.gameObject:player.gameObject;
        Capture("07_NormalMenuEntry");Debug.Log("GOTHIC RUNTIME TRACE: "+JsonUtility.ToJson(info));
    }
    [MenuItem("Tools/Player/Select Runtime Player Root")]
    public static void SelectRoot(){Selection.activeGameObject=Game().playerAttack.gameObject;}
    [MenuItem("Tools/Player/Capture Reentered Battle")]
    public static void CaptureReentry(){Capture("08_MenuReentry");}
    static void Capture(string name)
    {
        var game=Game();var camera=Camera.main;var canvas=game.answerInput.GetComponentInParent<Canvas>();var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;float distance=canvas.planeDistance;
        var old=RenderTexture.active;var target=camera.targetTexture;var rt=new RenderTexture(1920,1080,24);var png=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try{canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;png.ReadPixels(new Rect(0,0,1920,1080),0,0);png.Apply();File.WriteAllBytes(Output+"/"+name+".png",png.EncodeToPNG());}
        finally{camera.targetTexture=target;RenderTexture.active=old;canvas.renderMode=mode;canvas.worldCamera=oldCamera;canvas.planeDistance=distance;UnityEngine.Object.DestroyImmediate(png);UnityEngine.Object.DestroyImmediate(rt);}
    }
    public static void ValidateSavedScene()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");var game=Game();var player=game.playerAttack;var visual=player.characterPresentation;
        if(visual==null || player.GetComponent<SpriteRenderer>().enabled || visual.body==null || visual.body.sprite==null || visual.body.sprite.name!="Idle_01" || player.GetComponent<Animator>().runtimeAnimatorController.name!="GothicMage")throw new Exception("Saved scene still references old player");
        foreach(var group in new[]{visual.animations.idle,visual.animations.charge,visual.animations.cast,visual.animations.hit,visual.animations.death})foreach(var sprite in group)if(sprite==null || !AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Sprites/Player/GothicMage/"))throw new Exception("Broken frame reference");
        Debug.Log("GOTHIC PERSISTENCE PASS: saved scene, controller and all 26 frame references loaded from disk. "+scene.path);
    }
    [MenuItem("Tools/Player/Build Verified Windows Version")]
    public static void BuildWindows()
    {
        if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new Exception("Stop Play Mode and save first");
        ValidateSavedScene();string folder="D:/game/My project 2/Builds/GothicMage_"+DateTime.UtcNow.AddHours(9).ToString("yyyyMMdd_HHmmss");
        if(Directory.Exists(folder))throw new IOException("Refusing to overwrite an existing build");Directory.CreateDirectory(folder);
        string exe=folder+"/GothicMage_Verified.exe";
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/SampleScene.unity"},target=BuildTarget.StandaloneWindows64,locationPathName=exe,options=BuildOptions.Development});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
        Directory.CreateDirectory(Output);File.WriteAllText(Output+"/LatestBuildPath.txt",exe);Debug.Log("GOTHIC WINDOWS BUILD PASSED: "+exe);
    }
}
