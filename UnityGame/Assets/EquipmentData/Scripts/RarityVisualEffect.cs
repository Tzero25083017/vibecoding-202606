using UnityEngine;
using UnityEngine.UI;
namespace WordRpg.EquipmentData
{
    /// <summary>One mask-aware UI mesh per frame; no particle GameObjects, input handlers or generated textures.</summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class RarityVisualEffect : MaskableGraphic
    {
        public RarityVisualSettings settings;
        [HideInInspector] public GachaSystem.Rarity rarity=GachaSystem.Rarity.R;
        public bool compact=true;
        private float burstAt=-100;
        public static RarityVisualEffect Bind(Transform host,GachaSystem.Rarity rarity,bool compact=true)
        {
            Transform existing=host.Find("RarityVisualEffect");
            bool created=existing==null;
            var go=created?new GameObject("RarityVisualEffect",typeof(RectTransform),typeof(CanvasRenderer)):existing.gameObject;
            if(created)
            {
                // Establish the hierarchy and UI dependencies before Graphic.Awake/OnEnable.
                go.SetActive(false);
                go.layer=host.gameObject.layer;go.transform.SetParent(host,false);
                var rect=go.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                go.transform.SetAsFirstSibling();
            }
            // Also repair effects created by the previous script without duplicating the effect object.
            if(go.GetComponent<CanvasRenderer>()==null)go.AddComponent<CanvasRenderer>();
            var effect=go.GetComponent<RarityVisualEffect>();
            if(effect==null)effect=go.AddComponent<RarityVisualEffect>();
            var outline=host.GetComponent<Outline>();if(outline!=null)outline.enabled=false;
            effect.raycastTarget=false;effect.maskable=true;
            if(effect.settings==null)effect.settings=Resources.Load<RarityVisualSettings>("Equipment/RarityVisualSettings");
            effect.rarity=rarity;effect.compact=compact;effect.SetVerticesDirty();
            if(created)go.SetActive(true);
            return effect;
        }
        protected override void Awake()
        {
            // Existing serialized components may predate RequireComponent. Repair before the base UI lifecycle.
            if(GetComponent<CanvasRenderer>()==null)gameObject.AddComponent<CanvasRenderer>();
            base.Awake();
        }
        public void PlayAcquisition(){burstAt=Time.unscaledTime;SetVerticesDirty();}
        protected override void OnDisable(){burstAt=-100;base.OnDisable();}
        private void Update()
        {
            if(isActiveAndEnabled && !canvasRenderer.cull && (rarity==GachaSystem.Rarity.SR || rarity==GachaSystem.Rarity.SSR))SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(settings==null)return;
            Rect r=rectTransform.rect;float w=Mathf.Min(settings.borderWidth,Mathf.Min(r.width,r.height)/4);
            Color tint=rarity==GachaSystem.Rarity.SSR?settings.ssrColor:rarity==GachaSystem.Rarity.SR?settings.srColor:rarity==GachaSystem.Rarity.R?settings.rColor:new Color(.5f,.5f,.54f);
            float clock=Time.unscaledTime;
            bool gold=rarity==GachaSystem.Rarity.SSR,purple=rarity==GachaSystem.Rarity.SR;
            float breathe=.5f+.5f*Mathf.Sin(clock*Mathf.PI*2*settings.breathSpeed);
            if(gold)tint=Color.Lerp(tint,Color.white,.12f+.22f*breathe);
            Edge(vh,r,w,tint);
            if(!gold && !purple)return; // R has no glow, particles or looping motion.
            float intensity=gold?settings.ssrGlowIntensity:settings.srGlowIntensity;
            Color glow=tint;glow.a=intensity*(.35f+.65f*breathe);
            Edge(vh,Inset(r,w+1),Mathf.Max(1,w),glow);
            float burst=clock-burstAt;
            if(burst>=0 && burst<settings.burstDuration)
            {
                Color halo=tint;halo.a=(1-burst/settings.burstDuration)*.8f;
                Edge(vh,Inset(r,w*3+burst*4),w,halo);
            }
            if(!gold)return;
            for(int i=0;i<5;i++)
            {
                Vector2 p=Perimeter(Inset(r,w),Mathf.Repeat(clock*settings.goldFlowSpeed+i*.025f,1));
                Color flow=Color.Lerp(settings.ssrColor,Color.white,1f-i*.15f);flow.a=1-i*.14f;
                Pixel(vh,p,settings.pixelSize,flow);
            }
            int count=compact?settings.compactParticleCount:settings.resultParticleCount;
            for(int i=0;i<count;i++)
            {
                float life=Mathf.Repeat(clock/Mathf.Max(.1f,settings.particleLifetime)+i*.618034f,1);
                Vector2 p=Perimeter(Inset(r,w+settings.pixelSize*2),Mathf.Repeat(i*.381966f,1));
                p.y+=Mathf.Sin(life*Mathf.PI)*Mathf.Min(settings.floatDistance,8);
                Color star=settings.ssrColor;star.a=Mathf.Sin(life*Mathf.PI)*(.55f+.45f*Mathf.Sin(clock*3+i));
                Star(vh,p,settings.pixelSize*(.6f+.4f*Mathf.Sin(life*Mathf.PI)),star);
            }
            if(!compact && burst>=0 && burst<settings.burstDuration)
            {
                float progress=burst/settings.burstDuration;
                for(int i=0;i<settings.burstParticleCount;i++)
                {
                    Vector2 p=Perimeter(Inset(r,w+settings.pixelSize),Mathf.Repeat(i*.618034f,1));
                    p.y+=progress*settings.floatDistance;
                    Color star=Color.Lerp(settings.ssrColor,Color.white,(i%3)*.25f);star.a=1-progress;
                    Star(vh,p,settings.pixelSize*(1-progress*.5f),star);
                }
            }
        }
        private static Rect Inset(Rect r,float p)
        {p=Mathf.Clamp(p,0,Mathf.Max(0,Mathf.Min(r.width,r.height)*.45f));return new Rect(r.x+p,r.y+p,r.width-p*2,r.height-p*2);}
        private static Vector2 Perimeter(Rect r,float t)
        {
            float d=t*(r.width+r.height)*2;
            if(d<r.width)return new Vector2(r.xMin+d,r.yMax);d-=r.width;
            if(d<r.height)return new Vector2(r.xMax,r.yMax-d);d-=r.height;
            if(d<r.width)return new Vector2(r.xMax-d,r.yMin);d-=r.width;
            return new Vector2(r.xMin,r.yMin+d);
        }
        private static void Edge(VertexHelper vh,Rect r,float w,Color c)
        {
            Quad(vh,new Rect(r.xMin,r.yMin,r.width,w),c);Quad(vh,new Rect(r.xMin,r.yMax-w,r.width,w),c);
            Quad(vh,new Rect(r.xMin,r.yMin+w,w,Mathf.Max(0,r.height-w*2)),c);Quad(vh,new Rect(r.xMax-w,r.yMin+w,w,Mathf.Max(0,r.height-w*2)),c);
        }
        private static void Pixel(VertexHelper vh,Vector2 p,float size,Color c)
        {Quad(vh,new Rect(Mathf.Round(p.x-size/2),Mathf.Round(p.y-size/2),size,size),c);}
        private static void Star(VertexHelper vh,Vector2 p,float size,Color c)
        {Pixel(vh,p,size,c);Pixel(vh,p+Vector2.up*size,size*.5f,c);Pixel(vh,p-Vector2.up*size,size*.5f,c);Pixel(vh,p+Vector2.right*size,size*.5f,c);Pixel(vh,p-Vector2.right*size,size*.5f,c);}
        private static void Quad(VertexHelper vh,Rect r,Color c)
        {
            if(r.width<=0 || r.height<=0 || c.a<=0)return;
            int i=vh.currentVertCount;
            vh.AddVert(new Vector3(r.xMin,r.yMin),c,Vector2.zero);vh.AddVert(new Vector3(r.xMin,r.yMax),c,Vector2.zero);
            vh.AddVert(new Vector3(r.xMax,r.yMax),c,Vector2.zero);vh.AddVert(new Vector3(r.xMax,r.yMin),c,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i+2,i+3,i);
        }
    }
}
