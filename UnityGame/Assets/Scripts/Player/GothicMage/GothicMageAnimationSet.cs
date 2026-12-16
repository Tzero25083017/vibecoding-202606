using UnityEngine;

namespace WordRpg.Presentation
{
    [CreateAssetMenu(menuName="Word RPG/Gothic Mage Animation Set")]
    public class GothicMageAnimationSet : ScriptableObject
    {
        public Sprite[] idle, charge, cast, hit, death;
        public int[] deathLeftPixels = new[] {40,47,48,44,31,14};
        public Vector2[] idleHands, chargeHands, castHands, hitHands;
        public float pixelsPerUnit=50f;
        public float idleFps=6f, castFps=12f, hitFps=12f, deathFps=10f;
        public int releaseFrame=2;
        public float maximumChargeHold=0.045f;
        public float deathResultHold=0.25f;
        public Sprite[] Frames(GothicMagePresentation.Pose pose)
        {
            switch(pose){case GothicMagePresentation.Pose.Charge:return charge;case GothicMagePresentation.Pose.Cast:return cast;case GothicMagePresentation.Pose.Hit:return hit;case GothicMagePresentation.Pose.Death:return death;default:return idle;}
        }
        public Vector2 Hand(GothicMagePresentation.Pose pose,int frame)
        {
            Vector2[] hands=pose==GothicMagePresentation.Pose.Charge?chargeHands:pose==GothicMagePresentation.Pose.Cast?castHands:pose==GothicMagePresentation.Pose.Hit?hitHands:idleHands;
            return hands!=null && hands.Length>0?hands[Mathf.Clamp(frame,0,hands.Length-1)]:new Vector2(147,201);
        }
    }
}
