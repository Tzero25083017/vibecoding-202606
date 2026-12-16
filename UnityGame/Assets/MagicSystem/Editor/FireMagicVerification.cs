using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using WordRpg.Magic;

[InitializeOnLoad]
public static class FireMagicVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Output="D:/game/My project 2/Documentation/ProgressReview-20261209/FireFrames";
    static OpeningManager menu; static WordJudge game; static PlayerAttack caster;
    static EnemyMove mover; static PauseManager pause; static GachaSystem inventory;
    static int phase,tier,hp; static double next,deadline; static Vector3 before,paused;
    static string oldSave; static bool hadSave; static int[] items=new int[4];
    static int HP()=>(int)typeof(WordJudge).GetField("enemyHp",F).GetValue(game);
    static T Field<T>(string name)=>(T)typeof(PlayerAttack).GetField(name,F).GetValue(caster);
    static void Check(bool ok,string message){if(!ok)throw new Exception("FIRE stage="+phase+" tier="+tier+": "+message);}
    static FireMagicVerification(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("FireVerify",false)){next=EditorApplication.timeSinceStartup+1;deadline=next+120;EditorApplication.update+=Tick;}};}
    [MenuItem("Tools/Verification/Run Fire Lifecycle")]
    public static void Run(){if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save scene and stop Play Mode before testing."); Directory.CreateDirectory(Output); FireMagicSetup.BuildAssets(); EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");SessionState.SetBool("FireVerify",true);EditorApplication.isPlaying=true;}
    static void Type(string text){typeof(TMP_InputField).GetMethod("Append",F,null,new[]{typeof(string)},null).Invoke(game.answerInput,new object[]{text});game.answerInput.ForceLabelUpdate();}
    static void Capture(string stage)
    {
        Camera camera=Camera.main; Canvas canvas=game.answerInput.GetComponentInParent<Canvas>();
        var mode=canvas.renderMode; var cam=canvas.worldCamera; float distance=canvas.planeDistance;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        var rt=new RenderTexture(1920,1080,24);camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();
        var previous=RenderTexture.active;RenderTexture.active=rt;
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();
        File.WriteAllBytes(Output+"/Fire_"+(MagicRarity)tier+"_"+stage+".png",image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
        canvas.renderMode=mode;canvas.worldCamera=cam;canvas.planeDistance=distance;
    }
    static void Restore(){if(hadSave)PlayerPrefs.SetString("GachaSystem.Save.v1",oldSave);else PlayerPrefs.DeleteKey("GachaSystem.Save.v1");PlayerPrefs.Save();SessionState.SetBool("FireVerify",false);}
    static void Finish(int code){EditorApplication.update-=Tick;Restore();if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.isPlaying=false;}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout");double delay=.06;
            switch(phase)
            {
                case 0:
                    menu=UnityEngine.Object.FindAnyObjectByType<OpeningManager>();pause=UnityEngine.Object.FindAnyObjectByType<PauseManager>();
                    menu.openingVideo.Stop();menu.enabled=false;menu.openingScreen.SetActive(false);menu.menuBackground.SetActive(false);menu.menuUI.SetActive(false);
                    menu.gameRoot.SetActive(true);menu.gameUI.SetActive(true);game=menu.gameRoot.GetComponentInChildren<WordJudge>();caster=game.playerAttack;mover=game.enemy.GetComponent<EnemyMove>();inventory=game.gachaSystem;
                    hadSave=PlayerPrefs.HasKey("GachaSystem.Save.v1");oldSave=PlayerPrefs.GetString("GachaSystem.Save.v1");
                    break;
                case 1:
                    game.saveLearningHistory=false;
                    for(int i=0;i<4;i++)items[i]=inventory.AddEquipment(FireStaffCatalog.Create((MagicRarity)i,0,0,0));
                    Check(items[0]>=0,"equipment interface");
                    break;
                case 2:
                    inventory.Equip(items[tier]);game.ResetGame();game.StartRound();hp=HP();delay=.4;
                    Check(caster.magicProfile.settings.rarity==(MagicRarity)tier,"equipment rarity binding");
                    Check(caster.magicSpawnPoint.name=="MagicSpawnPoint","crystal origin");
                    break;
                case 3:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;
                    string word=game.wordText.text;Type(word.Substring(0,Mathf.Max(1,word.Length-1)));delay=.15;
                    break;
                case 4:
                    Capture("charge");before=mover.transform.position;
                    string answer=game.wordText.text;Type(answer.Substring(game.answerInput.text.Length));
                    break;
                case 5:
                    if(Field<GameObject>("activeProjectile")==null)return;
                    if(Vector3.Distance(Field<GameObject>("activeProjectile").transform.position,caster.magicSpawnPoint.position)<2f)return;
                    Check(HP()==hp,"premature damage");Check(mover.State==EnemyMove.BehaviourState.Approaching,"enemy stopped before contact");
                    Capture("flight");pause.PauseGame();paused=mover.transform.position;delay=.2;
                    break;
                case 6:
                    Check(mover.transform.position==paused,"pause movement");Check(!Field<AudioSource>("flightSource").isPlaying,"pause sound");pause.ResumeGame();
                    break;
                case 7:
                    if(HP()==hp)return;
                    Check(HP()==hp-25,"damage changed or repeated");Check(mover.State==EnemyMove.BehaviourState.Knockback,"missing knockback");
                    Check(Field<AudioSource>("flightSource")==null,"flight audio not stopped");
                    Check(Field<AudioSource>("explosionSource").isPlaying,"missing contact audio");
                    Capture("impact");delay=.08;
                    break;
                case 8:
                    Capture("knockback");delay=.6;break;
                case 9:
                    Check(HP()==hp-25,"duplicate hit");Check(!caster.IsCasting,"cast not cleaned");Check(mover.State==EnemyMove.BehaviourState.Approaching,"approach not resumed");
                    Debug.Log("FIRE VERIFIED "+(MagicRarity)tier+": charge/flight/contact/knockback, damage25, audio, pause, cleanup");
                    tier++;if(tier<4){phase=2;next=EditorApplication.timeSinceStartup+.1;return;}
                    game.ResetGame();game.StartRound();delay=.35;break;
                case 10:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;Type(game.wordText.text);break;
                case 11:
                    if(Field<GameObject>("activeProjectile")==null)return;
                    game.ResetGame();game.StartRound();hp=HP();delay=.7;break;
                case 12:
                    Check(HP()==hp && !caster.IsCasting && Field<GameObject>("activeProjectile")==null,"retry stale hit");
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;
                    Type(game.wordText.text);break;
                case 13:
                    if(Field<GameObject>("activeProjectile")==null)return;
                    var snapshot=Field<MagicVisualSettings>("castMagic");
                    Check(snapshot.rarity==MagicRarity.SSR,"cast visual snapshot");
                    int stronger=inventory.AddEquipment(FireStaffCatalog.Create(MagicRarity.N,73,0,0));inventory.Equip(stronger);
                    Check(Field<MagicVisualSettings>("castMagic").rarity==MagicRarity.SSR && caster.magicProfile.settings.rarity==MagicRarity.N,"equipment changed in-flight visual");
                    break;
                case 14:
                    if(HP()==hp)return;
                    Check(HP()==hp-25,"equipment changed in-flight damage");delay=.7;break;
                case 15:
                    inventory.Equip(items[0]);game.ResetGame();game.StartRound();delay=.35;break;
                case 16:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;
                    int errors=game.IncorrectInputCount;Type("#");Check(game.answerInput.text=="" && game.IncorrectInputCount>errors,"prefix error recording");
                    string target=game.wordText.text;Type(target.Substring(0,2));delay=.1;break;
                case 17:
                    game.answerInput.stringPosition=game.answerInput.text.Length;
                    typeof(TMP_InputField).GetMethod("KeyPressed",F).Invoke(game.answerInput,new object[]{Event.KeyboardEvent("backspace")});
                    Check(game.answerInput.text.Length==1,"native Backspace");
                    Type(game.wordText.text.Substring(1));break;
                case 18:
                    if(HP()==100)return;Check(HP()==75,"first normal hit");delay=.7;break;
                case 19:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;Type(game.wordText.text);break;
                case 20:
                    if(HP()==75)return;Check(HP()==50,"second normal hit");delay=.7;break;
                case 21:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;Type(game.wordText.text);break;
                case 22:
                    if(HP()==50)return;Check(HP()==25,"third normal hit");delay=.7;break;
                case 23:
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;Type(game.wordText.text);break;
                case 24:
                    if(HP()==25)return;Check(HP()==0 && mover.State==EnemyMove.BehaviourState.Dead,"death at contact");delay=1.5;break;
                case 25:
                    Check(HP()==100 && !caster.IsCasting && mover.State==EnemyMove.BehaviourState.Approaching,"next encounter cleanup");
                    menu.BackToMenu();Check(!caster.IsCasting && Field<GameObject>("activeImpact")==null,"menu cleanup");
                    Restore();Debug.Log("FIRE MAGIC PLAY MODE PASSED: 4 rarities, snapshot, native Backspace, error recording, 4-hit death, next encounter, retry/menu; screenshots="+Output);Finish(0);return;
            }
            phase++;next=EditorApplication.timeSinceStartup+delay;
        }
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
}
