using System;
using UnityEngine;
using WordRpg.Magic;

namespace WordRpg.Presentation
{
    /// <summary>Visual observer only: never owns HP, damage, input, equipment or projectile spawning.</summary>
    [DefaultExecutionOrder(100)]
    public class GothicMagePresentation : MonoBehaviour
    {
        public enum Pose { Idle, Charge, Cast, Hit, Death }
        public GothicMageAnimationSet animations;
        public SpriteRenderer body;
        public Animator characterAnimator;
        public PlayerAttack caster;
        public WordJudge battle;
        public MagicEquipmentBridge equipmentBridge;
        public GameObject resultPanel;
        public Pose CurrentPose {get;private set;}
        public int CurrentFrame {get;private set;}
        public bool IsDead => dead;
        public event Action<Pose,int> PoseChanged;
        private float progress, castStarted=-100f, castHoldEnd=-100f, castEnds=-100f, castSpeed=1f, hitEnds=-100f, deathStarted;
        private bool dead;
        private Vector3 bodyRest;
        private bool bodyRestCaptured;
        private CanvasGroup resultGroup;
        private float panelAlpha;
        private bool panelInteractable,panelBlocks,holdingPanel;

        private void OnEnable(){ResetVisual();}
        private void OnDisable(){RestorePanel();if(equipmentBridge!=null && equipmentBridge.StaffAnchor!=null)equipmentBridge.StaffAnchor.gameObject.SetActive(true);}
        public void SetCharge(float value)
        {
            progress=Mathf.Clamp01(value);
            if(!dead && Time.time>=castEnds && Time.time>=hitEnds)Apply(progress>0?Pose.Charge:Pose.Idle,true);
        }
        public void PlayCast(float releaseDelay)
        {
            if(dead)return;
            castStarted=Time.time;float hold=Mathf.Min(animations.maximumChargeHold,Mathf.Max(0,releaseDelay)*0.25f);
            castHoldEnd=castStarted+hold;
            castSpeed=(animations.releaseFrame/animations.castFps)/Mathf.Max(.001f,releaseDelay-hold);
            castEnds=castHoldEnd+(animations.cast.Length/animations.castFps)/Mathf.Max(.001f,castSpeed);
            progress=1f;Apply(hold>0?Pose.Charge:Pose.Cast,true);
        }
        public void PlayHit()
        {
            if(dead)return;
            if(battle!=null && battle.IsGameOver()){BeginDeath();return;}
            hitEnds=Time.time+animations.hit.Length/animations.hitFps;Apply(Pose.Hit,true);
        }
        public void CancelVisual()
        {
            if(dead)return;
            progress=0;castEnds=hitEnds=-100f;Apply(Pose.Idle,true);
        }
        private void ResetVisual()
        {
            RestorePanel();
            if(body!=null)
            {
                if(!bodyRestCaptured){bodyRest=body.transform.localPosition;bodyRestCaptured=true;}
                body.transform.localPosition=bodyRest;
            }
            dead=false;progress=0;castStarted=castHoldEnd=castEnds=hitEnds=-100f;
            if(body!=null)body.color=Color.white;
            if(equipmentBridge!=null && equipmentBridge.StaffAnchor!=null)equipmentBridge.StaffAnchor.gameObject.SetActive(true);
            Apply(Pose.Idle,true);
        }
        private void BeginDeath()
        {
            if(dead)return;
            dead=true;deathStarted=Time.time;progress=0;castEnds=hitEnds=-100f;
            if(equipmentBridge!=null && equipmentBridge.StaffAnchor!=null)equipmentBridge.StaffAnchor.gameObject.SetActive(false);
            Apply(Pose.Death,true);
        }
        private void LateUpdate()
        {
            if(animations==null || body==null || characterAnimator==null)return;
            if(battle!=null)
            {
                if(!dead && battle.IsGameOver())BeginDeath();
                else if(dead && !battle.IsGameOver())ResetVisual(); // The existing retry restores HP; equipment does not.
            }
            if(dead)
            {
                HoldResultUntilDeathFinishes();Apply(Pose.Death,false);KeepCorpseVisible();UpdateHand();return;
            }
            Pose wanted=Time.time<hitEnds?Pose.Hit:Time.time<castEnds?(Time.time<castHoldEnd?Pose.Charge:Pose.Cast):progress>0 && (caster==null || !caster.IsCasting)?Pose.Charge:Pose.Idle;
            Apply(wanted,false);UpdateHand();
        }
        private void Apply(Pose pose,bool restart)
        {
            if(animations==null || body==null || characterAnimator==null || animations.Frames(pose)==null || !characterAnimator.isActiveAndEnabled || !gameObject.activeInHierarchy)return;
            if (!characterAnimator.isInitialized) { characterAnimator.Rebind(); characterAnimator.Update(0f); }
            bool changed=CurrentPose!=pose;
            CurrentPose=pose;Sprite[] frames=animations.Frames(pose);if(frames.Length==0)return;
            if(pose==Pose.Charge)
            {
                int frame=Mathf.Clamp(Mathf.FloorToInt(progress*(frames.Length-1)+.0001f),0,frames.Length-1);
                characterAnimator.speed=0f;characterAnimator.Play("Charge",0,(frame+.001f)/frames.Length);characterAnimator.Update(0f);
            }
            else
            {
                characterAnimator.speed=pose==Pose.Cast?castSpeed:1f;
                if(restart || changed)
                {
                    float normalized=pose==Pose.Cast?Mathf.Clamp01((Time.time-castHoldEnd)/Mathf.Max(.001f,castEnds-castHoldEnd)):0f;
                    characterAnimator.Play(pose.ToString(),0,normalized);characterAnimator.Update(0f);
                }
                if(pose==Pose.Death && Time.time-deathStarted>=frames.Length/animations.deathFps)
                {
                    characterAnimator.speed=0f;characterAnimator.Play("Death",0,(frames.Length-1+.001f)/frames.Length);characterAnimator.Update(0f);
                }
            }
            CurrentFrame=Mathf.Max(0,Array.IndexOf(frames,body.sprite));
            UpdateHand();if(restart || changed)PoseChanged?.Invoke(pose,CurrentFrame);
        }
        private void UpdateHand()
        {
            if(dead || body==null || animations==null || equipmentBridge==null || equipmentBridge.StaffAnchor==null)return;
            Sprite[] frames=animations.Frames(CurrentPose);if(frames!=null)CurrentFrame=Mathf.Max(0,Array.IndexOf(frames,body.sprite));
            Vector2 hand=animations.Hand(CurrentPose,CurrentFrame);
            Vector3 point=body.transform.localPosition+new Vector3((hand.x-128f)/animations.pixelsPerUnit,(220f-hand.y)/animations.pixelsPerUnit,0f);
            equipmentBridge.StaffAnchor.localPosition=point;
            float angle=CurrentPose==Pose.Cast && CurrentFrame>=2 && CurrentFrame<=3?-48f:CurrentPose==Pose.Charge && CurrentFrame>=2?-35f:-20f;
            equipmentBridge.StaffAnchor.localRotation=Quaternion.Euler(0,0,angle);
        }
        // Only the dead body's visual layer is adjusted; the battle root/target never moves.
        private void KeepCorpseVisible()
        {
            var camera=Camera.main;
            if(camera==null || !camera.orthographic || animations.deathLeftPixels==null || animations.deathLeftPixels.Length==0)return;
            int left=animations.deathLeftPixels[Mathf.Clamp(CurrentFrame,0,animations.deathLeftPixels.Length-1)];
            Vector3 edge=body.transform.TransformPoint(new Vector3((left-128f)/animations.pixelsPerUnit,0,0));
            float missing=.01f-camera.WorldToViewportPoint(edge).x;
            if(missing<=0f)return;
            float correction=missing*camera.orthographicSize*2f*camera.aspect;
            float movement=correction*(1f-Mathf.Exp(-25f*Time.deltaTime));
            body.transform.localPosition+=body.transform.parent.InverseTransformVector(new Vector3(movement,0,0));
        }
        private void HoldResultUntilDeathFinishes()
        {
            if(resultPanel==null)return;
            float duration=animations.death.Length/animations.deathFps+animations.deathResultHold;
            if(Time.time-deathStarted<duration && resultPanel.activeInHierarchy)
            {
                if(!holdingPanel)
                {
                    resultGroup=resultPanel.GetComponent<CanvasGroup>();if(resultGroup==null)resultGroup=resultPanel.AddComponent<CanvasGroup>();
                    panelAlpha=resultGroup.alpha;panelInteractable=resultGroup.interactable;panelBlocks=resultGroup.blocksRaycasts;holdingPanel=true;
                }
                resultGroup.alpha=0;resultGroup.interactable=false;resultGroup.blocksRaycasts=false;
            }
            else if(holdingPanel)RestorePanel();
        }
        private void RestorePanel()
        {
            if(holdingPanel && resultGroup!=null){resultGroup.alpha=panelAlpha;resultGroup.interactable=panelInteractable;resultGroup.blocksRaycasts=panelBlocks;}
            holdingPanel=false;
        }
    }
}
