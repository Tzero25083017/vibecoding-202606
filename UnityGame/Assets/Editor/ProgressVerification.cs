using System;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using WordRpg.Combat;
using TMPro;

[InitializeOnLoad]
public static class ProgressVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Key="GachaSystem.Save.v1";
    const string MapKey="WordBeatQuest.UnlockedMapIndex.v1";
    static readonly string[] Keys={Key,Key+".UnreadableBackup","WordBeatQuest.WordProgress.v1","WordBeatQuest.WordProgress.v1.UnreadableBackup"};
    static OpeningManager menu; static WordJudge game; static GachaSystem gacha;
    static int phase,tier; static double next,deadline; static int gear;
    static void Check(bool condition,string message){if(!condition)throw new Exception("AUDIT phase "+phase+": "+message);}
    static void Call(object target,string name)=>target.GetType().GetMethod(name,F).Invoke(target,null);
    static void HP(int value)=>typeof(WordJudge).GetField("hp",F).SetValue(game,value);
    static int HP()=>(int)typeof(WordJudge).GetField("hp",F).GetValue(game);
    static void Seed(string value){PlayerPrefs.SetString(Key,value);Call(gacha,"Load");Call(gacha,"RefreshUI");}
    static ProgressVerification(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("ProgressVerify",false)){next=EditorApplication.timeSinceStartup+1;deadline=next+90;EditorApplication.update+=Tick;}};EditorApplication.quitting+=Restore;}
    [MenuItem("Tools/Verification/Run Progress Audit")]
    public static void Run()
    {
        if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Stop Play Mode and save pending scene edits before running verification.");
        foreach(string key in Keys){SessionState.SetBool("AuditHad"+key,PlayerPrefs.HasKey(key));SessionState.SetString("AuditValue"+key,PlayerPrefs.GetString(key));}
        SessionState.SetBool("ProgressVerify",true);
        SessionState.SetBool("AuditHadMap",PlayerPrefs.HasKey(MapKey));SessionState.SetInt("AuditMap",PlayerPrefs.GetInt(MapKey,0));PlayerPrefs.SetInt(MapKey,0);
        PlayerPrefs.SetString(Key,"{\"coins\":600,\"inventory\":[],\"equippedIndex\":-1}");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorApplication.isPlaying=true;
    }
    static void Restore()
    {
        if(!SessionState.GetBool("ProgressVerify",false))return;
        foreach(string key in Keys){if(SessionState.GetBool("AuditHad"+key,false))PlayerPrefs.SetString(key,SessionState.GetString("AuditValue"+key,""));else PlayerPrefs.DeleteKey(key);}
        PlayerPrefs.Save();SessionState.SetBool("ProgressVerify",false);
        if(SessionState.GetBool("AuditHadMap",false))PlayerPrefs.SetInt(MapKey,SessionState.GetInt("AuditMap",0));else PlayerPrefs.DeleteKey(MapKey);PlayerPrefs.Save();
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout");double delay=.12;
            switch(phase)
            {
                case 0:
                    menu=UnityEngine.Object.FindAnyObjectByType<OpeningManager>();gacha=menu.GetComponent<GachaSystem>();
                    menu.openingVideo.Stop();menu.openingScreen.SetActive(false);menu.menuUI.SetActive(true);menu.menuBackground.SetActive(true);
                    menu.enabled=false;game=menu.gameRoot.GetComponentInChildren<WordJudge>(true);game.saveLearningHistory=false;
                    foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    foreach(var t in root.GetComponentsInChildren<Transform>(true))Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"Missing Script: "+t.name);
                    Check(gacha.Coins==600 && gacha.FinalSPD==10,"legacy save defaults");
                    Check(gacha.nRate==55 && gacha.rRate==30 && gacha.srRate==12 && gacha.ssrRate==3,"production odds unexpectedly changed");
                    menu.OpenEquipmentFromMenu();Check(menu.equipmentPanel.activeInHierarchy,"gacha entry");break;
                case 1:
                    gacha.nRate=tier==0?100:0;gacha.rRate=tier==1?100:0;gacha.srRate=tier==2?100:0;gacha.ssrRate=tier==3?100:0;
                    int count=gacha.Inventory.Count;long coins=gacha.Coins;gacha.PullOne();gacha.PullOne();
                    Check(gacha.Coins==coins-gacha.pullCost && gacha.Inventory.Count==count+1,"duplicate debit/grant");
                    Check((int)gacha.Inventory[count].rarity==tier,"rarity/result mismatch");
                    Debug.Log("AUDIT pull verified "+(GachaSystem.Rarity)tier);
                    tier++;if(tier<4){next=EditorApplication.timeSinceStartup+delay;return;}break;
                case 2:
                    long balance=gacha.Coins;gacha.nRate=float.NaN;gacha.PullOne();Check(gacha.Coins==balance,"NaN probability charged");
                    gacha.nRate=55;gacha.rRate=30;gacha.srRate=12;gacha.ssrRate=3;
                    Call(gacha,"Load");Check(gacha.Inventory.Count==4 && gacha.Coins==200,"pull save reload");
                    gear=gacha.AddEquipment(new GachaSystem.Equipment{id="audit.staff",displayName="検証",rarity=GachaSystem.Rarity.SR,atk=10,def=5,maxHp=50,spd=7});
                    gacha.Equip(gear);CombatStats stats=gacha.FinalStats;
                    Check(stats.ATK==35 && stats.DEF==5 && stats.MaxHP==150 && stats.SPD==17,"common stats");
                    Check(CombatStats.DamageAfterDefense(10,5)==5 && CombatStats.DamageAfterDefense(1,999)==0,"defense calculation");
                    var max=CombatStats.Calculate(int.MaxValue,0,100,10,gacha.Equipped);Check(max.ATK==int.MaxValue,"stat overflow");
                    Call(gacha,"Load");Check(gacha.FinalSPD==17,"new SPD persisted");
                    typeof(OpeningManager).GetMethod("BeginGame",F).Invoke(menu,new object[]{0});delay=.7;break;
                case 3:
                    Check(game.IsRoundActive && HP()==150,"battle stats/start");
                    var group=menu.equipmentPanel.GetComponent<CanvasGroup>();Check(!menu.equipmentPanel.activeInHierarchy && !group.blocksRaycasts && !group.interactable,"hidden UI interception");
                    HP(20);gacha.Unequip();Check(HP()==0 && !game.IsRoundActive && !game.playerAttack.IsCasting,"HP removal did not finish battle");
                    gacha.Equip(gear);Check(HP()==0,"equipment resurrected defeated player");
                    menu.RetryGame();delay=.7;break;
                case 4:
                    Check(HP()==150 && game.IsRoundActive,"retry full HP");
                    int canceled=0;game.playerAttack.CastAt(null,()=>{throw new Exception("null target hit");},()=>canceled++);
                    Check(canceled==1 && !game.playerAttack.IsCasting,"invalid target cancellation");
                    menu.musicBeatManager.ResetMusicGame();menu.BackToMenu();delay=.6;break;
                case 5:
                    Check(!game.IsRoundActive && !game.playerAttack.IsCasting,"delayed start after menu");
                    Check(typeof(MusicBeatManager).GetField("startRoutine",F).GetValue(menu.musicBeatManager)==null,"pending start coroutine");
                    game.StartRound();Check(!game.IsRoundActive,"inactive battle accepted start");
                    menu.OpenEquipmentFromMenu();Check(menu.equipmentPanel.activeInHierarchy,"gacha reopen");
                    Seed("{\"coins\":20,\"inventory\":[null],\"equippedIndex\":0}");
                    gacha.Equip(0);Check(!gacha.TryGetEquipment(0,out _) && gacha.Equipped==null,"null legacy item");
                    Seed("{broken-json");Check(gacha.Coins==0 && PlayerPrefs.HasKey(Key+".UnreadableBackup"),"corrupt save recovery");
                    PlayerPrefs.SetString("WordBeatQuest.WordProgress.v1","{broken-json");game.saveLearningHistory=true;Call(game,"LoadLearningHistory");game.saveLearningHistory=false;
                    Check(PlayerPrefs.HasKey("WordBeatQuest.WordProgress.v1.UnreadableBackup"),"corrupt learning recovery");
                    PlayerPrefs.SetString("WordBeatQuest.WordProgress.v1","{\"records\":[{\"word\":\"game\",\"mistakeCount\":3},{\"word\":\"foreign-map-word\",\"mistakeCount\":99}]}");
                    game.saveLearningHistory=true;Call(game,"LoadLearningHistory");game.saveLearningHistory=false;
                    typeof(WordJudge).GetField("bossEncounterActive",F).SetValue(game,true);
                    var pool=(string[])typeof(WordJudge).GetMethod("GetActiveWordPool",F).Invoke(game,null);
                    Check(Array.IndexOf(pool,"game")>=0 && Array.IndexOf(pool,"foreign-map-word")<0,"Boss review leaked another map");
                    gear=gacha.AddEquipment(new GachaSystem.Equipment{id="boss.audit",displayName="検証",rarity=GachaSystem.Rarity.N,atk=1000});gacha.Equip(gear);
                    game.maps[0].normalEnemiesBeforeBoss=0;typeof(OpeningManager).GetMethod("BeginGame",F).Invoke(menu,new object[]{0});delay=.7;break;
                case 6:
                    Check((bool)typeof(WordJudge).GetField("bossEncounterActive",F).GetValue(game),"Boss not selected");
                    Check((int)typeof(WordJudge).GetField("enemyHp",F).GetValue(game)==game.maps[0].bossEnemy.maxHP,"Boss full HP");
                    if(!game.IsRoundActive || game.answerInput.readOnly)return;
                    typeof(TMP_InputField).GetMethod("Append",F,null,new[]{typeof(string)},null).Invoke(game.answerInput,new object[]{game.wordText.text});delay=1.5;break;
                case 7:
                    Check(game.IsGameComplete && game.IsMapUnlocked(1),"Boss victory/map unlock");
                    typeof(WordJudge).GetField("mapProgressLoaded",F).SetValue(game,false);Check(game.IsMapUnlocked(1),"map progress reload");
                    menu.BackToMenu();typeof(OpeningManager).GetMethod("BeginGame",F).Invoke(menu,new object[]{0});delay=.7;break;
                case 8:
                    Check((int)typeof(WordJudge).GetField("enemyHp",F).GetValue(game)==game.maps[0].bossEnemy.maxHP && !game.IsGameComplete,"Boss retry full HP");
                    Debug.Log("AUDIT BOSS PASS: map-scoped review, configured Boss selection, full HP on retry, victory, unlock and progress reload; high ATK can still skip review minimum (not implemented)");
                    Debug.Log("AUDIT PASS: scene scripts, four rarity pulls, debit guard, reload, legacy/new SPD, shared stats, HP defeat, invalid target, retry, delayed-menu cleanup, null/corrupt save");
                    Finish(0);return;
            }
            phase++;next=EditorApplication.timeSinceStartup+delay;
        }
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code){EditorApplication.update-=Tick;Restore();if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.isPlaying=false;}
}
