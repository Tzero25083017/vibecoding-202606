using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using WordRpg.Magic;
using WordRpg.Presentation;

[InitializeOnLoad]
public static class GothicMageVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Flag="GothicMageVerify",Key="GachaSystem.Save.v1";
    const string Output="D:/game/My project 2/Documentation/GothicMageReview/Actual";
    static OpeningManager menu;static WordJudge game;static PlayerAttack caster;static GothicMagePresentation visual;
    static int phase,tier;static double next,deadline;static int[] items=new int[4];
    static int HP()=>(int)typeof(WordJudge).GetField("hp",F).GetValue(game);
    static T Field<T>(string name)=>(T)typeof(PlayerAttack).GetField(name,F).GetValue(caster);
    static void Check(bool ok,string text){if(!ok)throw new Exception("MAGE TEST phase="+phase+": "+text);}
    static GothicMageVerification(){EditorApplication.playModeStateChanged+=m=>{if(m==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag,false)){next=EditorApplication.timeSinceStartup+1;deadline=next+90;EditorApplication.update+=Tick;}};EditorApplication.quitting+=Restore;}
    [MenuItem("Tools/Player/Install and Verify Gothic Mage")]
    public static void InstallAndRun(){GothicMageSetup.Install();Run();}
    [MenuItem("Tools/Player/Verify Gothic Mage")]
    public static void Run()
    {
        if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save pending scene edits and stop Play Mode first.");
        SessionState.SetBool("MageHadSave",PlayerPrefs.HasKey(Key));SessionState.SetString("MageSave",PlayerPrefs.GetString(Key));SessionState.SetBool(Flag,true);
        PlayerPrefs.SetString(Key,"{\"coins\":0,\"inventory\":[],\"equippedIndex\":-1}");
        Directory.CreateDirectory(Output);EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorApplication.isPlaying=true;
    }
    static void Restore(){if(!SessionState.GetBool(Flag,false))return;if(SessionState.GetBool("MageHadSave",false))PlayerPrefs.SetString(Key,SessionState.GetString("MageSave",""));else PlayerPrefs.DeleteKey(Key);PlayerPrefs.Save();SessionState.SetBool(Flag,false);}
    static void Finish(int code){EditorApplication.update-=Tick;Restore();if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.isPlaying=false;}
    static void Type(string text){typeof(TMP_InputField).GetMethod("Append",F,null,new[]{typeof(string)},null).Invoke(game.answerInput,new object[]{text});game.answerInput.ForceLabelUpdate();}
    static void Capture(string name)
    {
        foreach(var effect in UnityEngine.Object.FindObjectsByType<PixelMagicEffect>(FindObjectsSortMode.None))effect.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);
        var camera=Camera.main;var canvas=game.answerInput.GetComponentInParent<Canvas>();var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;var distance=canvas.planeDistance;
        var previous=RenderTexture.active;var previousTarget=camera.targetTexture;var rt=new RenderTexture(1920,1080,24);var png=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try{canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;png.ReadPixels(new Rect(0,0,1920,1080),0,0);png.Apply();File.WriteAllBytes(Output+"/"+name+".png",png.EncodeToPNG());}
        finally{camera.targetTexture=previousTarget;RenderTexture.active=previous;canvas.renderMode=mode;canvas.worldCamera=oldCamera;canvas.planeDistance=distance;UnityEngine.Object.DestroyImmediate(png);UnityEngine.Object.DestroyImmediate(rt);}
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout");double delay=.03;
            switch(phase)
            {
                case 0:
                    menu=UnityEngine.Object.FindAnyObjectByType<OpeningManager>();menu.openingVideo.Stop();menu.enabled=false;menu.openingScreen.SetActive(false);menu.menuBackground.SetActive(false);menu.menuUI.SetActive(false);
                    game=menu.gameRoot.GetComponentInChildren<WordJudge>(true);game.saveLearningHistory=false;menu.gameRoot.SetActive(true);menu.gameUI.SetActive(true);caster=game.playerAttack;visual=caster.characterPresentation;
                    Check(visual!=null,"Install Gothic Mage before running verification");break;
                case 1:
                    game.ResetGame();game.StartRound();delay=.35;break;
                case 2:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;
                    Check(!caster.GetComponent<SpriteRenderer>().enabled,"legacy body visible");Check(visual.characterAnimator.runtimeAnimatorController.name=="GothicMage","legacy controller");
                    Check(Array.IndexOf(visual.animations.idle,visual.body.sprite)>=0,"idle frame");Capture("01_Idle");
                    Type(game.wordText.text.Substring(0,2));delay=.1;break;
                case 3:
                    Check(visual.CurrentPose==GothicMagePresentation.Pose.Charge,"charge pose");Capture("02_Charge");
                    Type(game.wordText.text.Substring(game.answerInput.text.Length));
                    Check(visual.body.sprite==visual.animations.charge[5],"maximum charge frame");Capture("03_MaximumCharge");break;
                case 4:
                    if(Field<GameObject>("activeProjectile")==null)return;
                    Check(visual.CurrentPose==GothicMagePresentation.Pose.Cast,"cast not aligned to projectile spawn");Capture("04_Cast");delay=.8;break;
                case 5:
                    if(!game.IsRoundActive)return;
                    Check((int)typeof(WordJudge).GetField("enemyHp",F).GetValue(game)==75,"contact damage changed");
                    for(int i=0;i<4;i++)items[i]=game.gachaSystem.AddEquipment(FireStaffCatalog.Create((MagicRarity)i,0,0,0));
                    game.gachaSystem.Equip(items[0]);delay=.1;break;
                case 6:
                    Check(caster.magicProfile.settings.rarity==(MagicRarity)tier,"staff rarity");Check(Array.IndexOf(visual.animations.idle,visual.body.sprite)>=0,"equipment changed character");Capture("Equipment_"+(MagicRarity)tier);
                    tier++;if(tier<4){game.gachaSystem.Equip(items[tier]);next=EditorApplication.timeSinceStartup+.1;return;}break;
                case 7:
                    if(visual.CurrentPose!=GothicMagePresentation.Pose.Hit)return;
                    Check(HP()==90,"real enemy damage");Capture("05_Hit");delay=.45;break;
                case 8:
                    typeof(WordJudge).GetField("hp",F).SetValue(game,10); // Wounded-player fixture; next real enemy hit is lethal.
                    break;
                case 9:
                    if(!visual.IsDead)return;delay=.65;break;
                case 10:
                    Check(HP()==0 && !game.IsRoundActive && !caster.IsCasting,"death combat lock");Check(visual.body.sprite==visual.animations.death[5],"death final frame hold");Capture("06_Death");
                    game.gachaSystem.Equip(items[3]);int canceled=0;caster.CastAt(game.enemy.transform,()=>{throw new Exception("dead cast hit");},()=>canceled++);
                    Check(canceled==1 && !caster.IsCasting && visual.IsDead,"dead equipment/cast resurrected player");menu.RetryGame();delay=.7;break;
                case 11:
                    Check(HP()==100 && !visual.IsDead && visual.CurrentPose==GothicMagePresentation.Pose.Idle,"retry animation reset");menu.BackToMenu();delay=.1;break;
                case 12:
                    Check(!caster.IsCasting && Field<GameObject>("activeProjectile")==null,"menu projectile cleanup");
                    typeof(OpeningManager).GetMethod("BeginGame",F).Invoke(menu,new object[]{0});delay=.7;break;
                case 13:
                    Check(game.IsRoundActive && !caster.GetComponent<SpriteRenderer>().enabled && Array.IndexOf(visual.animations.idle,visual.body.sprite)>=0,"re-entry old character residue");
                    Check(caster.transform.GetComponentsInChildren<Transform>(true).Length>0 && visual.equipmentBridge.MagicSpawnPoint!=null,"weapon anchors missing");
                    Capture("08_MenuReentry");
                    Debug.Log("GOTHIC MAGE PLAY MODE PASSED: idle, charge, full charge, cast, real hit/death, four staffs, contact damage, retry, menu/re-entry. Screenshots="+Output);Finish(0);return;
            }
            phase++;next=EditorApplication.timeSinceStartup+delay;
        }
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
}
