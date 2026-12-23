using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WordRpg.GachaPresentation
{
/// <summary>Presentation adapted from the team's GachaAnimationTest. Never rolls, spends, grants or saves items.</summary>
public sealed class TeamRoulettePresentation : MonoBehaviour
{
    // Original three-hole presentation: only R, SR and SSR enter the active pool.
    public enum TestRarity { R, SR, SSR }
    [Header("Team roulette animation")]
    [Min(1f)] public float animationDuration = 8.5f;
    [Range(5f,7f)] public float rotationLoops = 6f;
    [Min(.1f)] public float startRadius = 3.2f;
    [Min(.05f)] public float endRadius = .45f;
    [Min(.1f)] public float marbleSize = .28f;
    [Min(0f)] public float finalWobble = .16f;
    [Min(0f)] public float holeGlowDuration = .65f;
    public Vector3 rHolePosition = new Vector3(-1.15f,-.55f,0);
    public Vector3 srHolePosition = new Vector3(1.15f,-.55f,0);
    public Vector3 ssrHolePosition = new Vector3(0,1.15f,0);
    [Header("Audio (uses existing SE volume / mute / mixer routing)")]
    public AudioSource seSettingsSource;
    public AudioClip spinAudioClip, rImpactAudioClip, srImpactAudioClip, ssrImpactAudioClip;
    [Range(0,1)] public float rollingVolume = 1f;
    [Range(0,1)] public float impactVolume = 1f;
    private GachaSystem gachaSystem;
    private GameObject wheelObject, marbleObject, particleObject;
    private readonly Dictionary<TestRarity,SpriteRenderer> holes = new Dictionary<TestRarity,SpriteRenderer>();
    private readonly Dictionary<TestRarity,TMP_Text> holeLabels = new Dictionary<TestRarity,TMP_Text>();
    private SpriteRenderer wheelRenderer, marbleRenderer, impactFlashRenderer, activeHoleGlow;
    private TrailRenderer marbleTrail;
    private const int ParticlesPerRing=12;
    private readonly SpriteRenderer[] impactParticles = new SpriteRenderer[ParticlesPerRing*2];
    private Color idleHoleColor;
    private Vector3 idleHoleScale, wheelBaseLocalPosition;
    private AudioSource audioSource;
    private Sprite pixelSprite, circleSprite;
    private Transform visualRoot;
    private Camera previewCamera;
    private RenderTexture previewTexture;
    private Canvas formalCanvas;
    private Button skipButton;
    private Coroutine animationRoutine;
    private bool initialized, isAnimating, skipRequested, audioPaused;
    private int presentationId=-1;
    private TestRarity activeRarity;

    public void Initialize(GachaSystem model)
    {
        if(initialized || model==null)return;
        gachaSystem=model;
        var menu=model.GetComponent<OpeningManager>();
        var player=menu!=null && menu.gameRoot!=null?menu.gameRoot.GetComponentInChildren<PlayerAttack>(true):null;
        if(seSettingsSource==null && player!=null)seSettingsSource=player.attackAudioSource;
        if(spinAudioClip==null)spinAudioClip=Resources.Load<AudioClip>("GachaTeam/Audio/Marble_Roll");
        if(rImpactAudioClip==null)rImpactAudioClip=Resources.Load<AudioClip>("GachaTeam/Audio/R_Impact");
        if(srImpactAudioClip==null)srImpactAudioClip=Resources.Load<AudioClip>("GachaTeam/Audio/SR_Impact");
        if(ssrImpactAudioClip==null)ssrImpactAudioClip=Resources.Load<AudioClip>("GachaTeam/Audio/SSR_Impact");
        audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
        visualRoot=new GameObject("Team Gacha Visual Stage").transform;
        visualRoot.position=new Vector3(1000,0,0);
        BuildVisuals();
        foreach(var child in visualRoot.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
        BuildEmbeddedPreview();
        model.RouletteAnimationRequested+=PlayResult;
        model.RollingSoundRequested+=PlayRollingSound;
        model.HoleSoundRequested+=PlayHoleSound;
        model.PullPresentationClosed+=CancelPresentation;
        initialized=true;
        model.useExternalPullPresentation=true;
        SetStageActive(false);
    }

    private void BuildEmbeddedPreview()
    {
        Color background = new Color(0.035f, 0.045f, 0.08f);
        previewTexture = new RenderTexture(720, 720, 24) { name = "Gacha Preview", filterMode = FilterMode.Point };
        GameObject cameraObject = new GameObject("Gacha Preview Camera", typeof(Camera));
        cameraObject.transform.SetParent(visualRoot, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -10f);
        Camera formalCamera = cameraObject.GetComponent<Camera>();
        formalCamera.orthographic = true;
        formalCamera.orthographicSize = 5.5f;
        formalCamera.clearFlags = CameraClearFlags.SolidColor;
        formalCamera.backgroundColor = background;
        formalCamera.farClipPlane = 25f;
        formalCamera.targetTexture = previewTexture;
        formalCamera.cullingMask = 1 << 31;
        previewCamera = formalCamera;

        GameObject canvasObject = new GameObject("Gacha Animation Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        formalCanvas = canvasObject.GetComponent<Canvas>();
        formalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        formalCanvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        GameObject panel = new GameObject("Backdrop", typeof(Image));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(formalCanvas.transform, false);
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = panelRect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = background;

        GameObject preview = new GameObject("Wheel Preview", typeof(RawImage), typeof(AspectRatioFitter));
        RectTransform previewRect = preview.GetComponent<RectTransform>();
        previewRect.SetParent(panelRect, false);
        RawImage previewImage = preview.GetComponent<RawImage>();
        previewImage.texture = previewTexture;
        previewImage.raycastTarget = false;
        AspectRatioFitter fitter = preview.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = 1f;
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        foreach (TestRarity rarity in holes.Keys)
        {
            Vector3 position = HolePosition(rarity);
            Vector2 anchor = new Vector2(0.5f + position.x / 11f, 0.5f + position.y / 11f);
            TextMeshProUGUI label = CreateText(previewRect, $"Label {rarity}", anchor, new Vector2(64f, 24f), Vector2.zero, 20f, RarityColor(rarity));
            label.text = rarity.ToString();
            holeLabels[rarity] = label;
            label.raycastTarget = false;
        }
        skipButton = CreateButton(panelRect, "Skip Animation", Vector2.zero, new Color(0.20f, 0.24f, 0.34f), RequestSkip);
        RectTransform skipRect = (RectTransform)skipButton.transform;
        skipRect.anchorMin = skipRect.anchorMax = Vector2.one;
        skipRect.pivot = Vector2.one;
        skipRect.anchoredPosition = new Vector2(-24f, -24f);
        skipButton.gameObject.SetActive(false);

    }

    private void RequestSkip()
    {
        if (!isAnimating || skipRequested) return;
        skipRequested = true;
        if (skipButton != null) skipButton.interactable = false;
        if (audioSource != null) audioSource.Stop();
    }

    private void PlayResult(int id,GachaSystem.Equipment item,GachaSystem.Rarity rarity)
    {
        if(gachaSystem==null || id!=gachaSystem.ActivePullPresentationId)return;
        if(!initialized || !isActiveAndEnabled || item==null || isAnimating)
        { gachaSystem.CompletePullPresentation(id);return; }
        activeRarity=item.rarity==GachaSystem.Rarity.SR?TestRarity.SR:item.rarity==GachaSystem.Rarity.SSR?TestRarity.SSR:TestRarity.R;
        presentationId=id;
        SetStageActive(true);
        animationRoutine=StartCoroutine(PlayAnimation(activeRarity));
    }
    private void PlayRollingSound(int id)
    {
        if(id!=presentationId || audioSource==null)return;
        SyncAudio();audioSource.volume*=rollingVolume;audioSource.clip=spinAudioClip;audioSource.loop=true;
        if(spinAudioClip!=null)audioSource.Play();
    }
    private void PlayHoleSound(int id)
    {
        if(id!=presentationId || audioSource==null)return;
        audioSource.Stop();audioSource.loop=false;SyncAudio();
        AudioClip impact=activeRarity==TestRarity.R?rImpactAudioClip:activeRarity==TestRarity.SR?srImpactAudioClip:ssrImpactAudioClip;
        if(impact!=null)audioSource.PlayOneShot(impact,impactVolume);
    }
    private void SyncAudio()
    {
        if(audioSource==null)return;
        audioSource.volume=seSettingsSource!=null?seSettingsSource.volume:1;
        audioSource.mute=seSettingsSource!=null && seSettingsSource.mute;
        audioSource.outputAudioMixerGroup=seSettingsSource!=null?seSettingsSource.outputAudioMixerGroup:null;
        audioSource.ignoreListenerVolume=seSettingsSource!=null && seSettingsSource.ignoreListenerVolume;
        audioSource.ignoreListenerPause=seSettingsSource!=null && seSettingsSource.ignoreListenerPause;
    }
    private void LateUpdate()
    {
        if(!initialized)return;
        SyncAudio();if(audioSource.loop)audioSource.volume*=rollingVolume;
        bool paused=Time.timeScale<=0;
        if(paused!=audioPaused){audioPaused=paused;if(paused)audioSource.Pause();else audioSource.UnPause();}
    }
    private void CancelPresentation()
    {
        if(animationRoutine!=null)StopCoroutine(animationRoutine);
        animationRoutine=null;isAnimating=false;presentationId=-1;skipRequested=false;audioPaused=false;
        if(audioSource!=null)audioSource.Stop();
        if(marbleObject!=null)marbleObject.SetActive(false);
        if(marbleTrail!=null){marbleTrail.emitting=false;marbleTrail.Clear();}
        if(wheelObject!=null)wheelObject.transform.localPosition=wheelBaseLocalPosition;
        ClearImpact();
        SetStageActive(false);
    }
    private void SetStageActive(bool active)
    {
        if(visualRoot!=null)visualRoot.gameObject.SetActive(active);
        if(formalCanvas!=null)formalCanvas.gameObject.SetActive(active);
    }
    private void OnEnable()
    {
        if(!initialized)return;
        SetStageActive(false);
        foreach(var pair in holeLabels)
        {
            OpeningManager.SupportJapanese(pair.Value);pair.Value.color=RarityColor(pair.Key);
            pair.Value.fontSize=20;pair.Value.enableAutoSizing=false;
        }
    }
    private void OnDisable()
    {
        int interrupted=presentationId;
        CancelPresentation();
        // A disabled presentation cannot leave an already awarded pull permanently locked.
        if(initialized && interrupted>=0 && gachaSystem!=null)gachaSystem.CompletePullPresentation(interrupted);
    }
    private void OnDestroy()
    {
        if(gachaSystem!=null)
        {
            gachaSystem.RouletteAnimationRequested-=PlayResult;gachaSystem.RollingSoundRequested-=PlayRollingSound;
            gachaSystem.HoleSoundRequested-=PlayHoleSound;gachaSystem.PullPresentationClosed-=CancelPresentation;
            gachaSystem.useExternalPullPresentation=false;
        }
        if(formalCanvas!=null)Destroy(formalCanvas.gameObject);
        if(previewTexture!=null){previewTexture.Release();Destroy(previewTexture);}
        if(marbleTrail!=null && marbleTrail.sharedMaterial!=null)Destroy(marbleTrail.sharedMaterial);
        if(visualRoot!=null)Destroy(visualRoot.gameObject);
        if(pixelSprite!=null){Destroy(pixelSprite.texture);Destroy(pixelSprite);}
        if(circleSprite!=null){Destroy(circleSprite.texture);Destroy(circleSprite);}
    }
    private Vector3 HolePosition(TestRarity rarity) => rarity == TestRarity.R ? rHolePosition : rarity == TestRarity.SR ? srHolePosition : ssrHolePosition;

    private static Color RarityColor(TestRarity rarity) => rarity == TestRarity.R ? new Color(0.35f, 0.6f, 1f) : rarity == TestRarity.SR ? new Color(0.8f, 0.4f, 1f) : new Color(1f, 0.75f, 0.2f);

    private static float EaseOutCubic(float value)=>1f-Mathf.Pow(1f-value,3f);
    private void BuildVisuals()
    {
        pixelSprite = CreatePixelSprite();
        circleSprite = CreateCircleSprite(96);
        if (wheelObject == null)
        {
            wheelObject = new GameObject("Gacha Wheel");
            wheelObject.transform.SetParent(visualRoot, false);
        }
        wheelRenderer = wheelObject.GetComponent<SpriteRenderer>();
        if (wheelRenderer == null) wheelRenderer = wheelObject.AddComponent<SpriteRenderer>();
        wheelRenderer.sprite = circleSprite;
        wheelRenderer.color = new Color(0.045f, 0.06f, 0.09f, 1f);
        wheelRenderer.sortingOrder = 0;
        wheelObject.transform.localScale = new Vector3(8.4f, 8.4f, 1f);

        CreateRing("Outer Track", 3.55f, new Color(0.36f, 0.39f, 0.45f, 1f), 1);
        CreateRing("Inner Track", 2.95f, new Color(0.18f, 0.2f, 0.25f, 1f), 2);
        CreateHole(TestRarity.R, rHolePosition, new Color(0.18f, 0.42f, 0.95f, 1f));
        CreateHole(TestRarity.SR, srHolePosition, new Color(0.68f, 0.22f, 0.95f, 1f));
        CreateHole(TestRarity.SSR, ssrHolePosition, new Color(1f, 0.65f, 0.08f, 1f));

        if (marbleObject == null)
        {
            marbleObject = new GameObject("Steel Marble");
            marbleObject.transform.SetParent(visualRoot, false);
        }
        marbleRenderer = marbleObject.GetComponent<SpriteRenderer>();
        if (marbleRenderer == null) marbleRenderer = marbleObject.AddComponent<SpriteRenderer>();
        marbleRenderer.sprite = pixelSprite;
        marbleRenderer.color = new Color(0.92f, 0.96f, 1f, 1f);
        marbleRenderer.sortingOrder = 10;
        marbleObject.transform.localScale = Vector3.one * marbleSize;

        marbleTrail = marbleObject.GetComponent<TrailRenderer>();
        if (marbleTrail == null) marbleTrail = marbleObject.AddComponent<TrailRenderer>();
        marbleTrail.time = 0.16f;
        marbleTrail.startWidth = marbleSize * 0.55f;
        marbleTrail.endWidth = 0f;
        marbleTrail.minVertexDistance = 0.04f;
        marbleTrail.numCapVertices = 2;
        marbleTrail.sortingOrder = 9;
        marbleTrail.material = CreateGlowMaterial(new Color(0.65f, 0.85f, 1f, 0.65f));
        marbleTrail.emitting = false;

        GameObject highlight = new GameObject("Metal Highlight");
        highlight.transform.SetParent(marbleObject.transform, false);
        highlight.transform.localPosition = new Vector3(-0.18f, 0.18f, -0.08f);
        highlight.transform.localScale = Vector3.one * 0.22f;
        SpriteRenderer highlightRenderer = highlight.AddComponent<SpriteRenderer>();
        highlightRenderer.sprite = circleSprite;
        highlightRenderer.color = new Color(1f, 1f, 1f, 0.75f);
        highlightRenderer.sortingOrder = 11;
        marbleObject.SetActive(false);

        if (particleObject == null)
        {
            particleObject = new GameObject("Gacha Particles");
            particleObject.transform.SetParent(visualRoot, false);
        }

        for (int i = 0; i < impactParticles.Length; i++)
        {
            GameObject particle = new GameObject($"Impact Pixel {i + 1}");
            particle.transform.SetParent(particleObject.transform, false);
            SpriteRenderer renderer = particle.AddComponent<SpriteRenderer>();
            renderer.sprite = pixelSprite;
            renderer.sortingOrder = 13;
            particle.SetActive(false);
            impactParticles[i] = renderer;
        }

        GameObject impactFlash = new GameObject("Impact Flash");
        impactFlash.transform.SetParent(visualRoot, false);
        impactFlashRenderer = impactFlash.AddComponent<SpriteRenderer>();
        impactFlashRenderer.sprite = circleSprite;
        impactFlashRenderer.color = Color.clear;
        impactFlashRenderer.sortingOrder = 12;
        impactFlash.SetActive(false);
    }

    private void CreateRing(string objectName, float radius, Color color, int sortingOrder)
    {
        GameObject ring = new GameObject(objectName);
        ring.transform.SetParent(visualRoot, false);
        SpriteRenderer renderer = ring.AddComponent<SpriteRenderer>();
        renderer.sprite = circleSprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        ring.transform.localScale = Vector3.one * radius * 2f;
    }

    private void CreateHole(TestRarity rarity, Vector3 position, Color color)
    {
        GameObject hole = new GameObject($"Hole {rarity}");
        hole.transform.SetParent(visualRoot, false);
        hole.transform.localPosition = position;
        SpriteRenderer renderer = hole.AddComponent<SpriteRenderer>();
        renderer.sprite = circleSprite;
        renderer.color = new Color(0.025f, 0.02f, 0.04f, 1f);
        renderer.sortingOrder = 4;
        hole.transform.localScale = Vector3.one * 0.72f;

        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(hole.transform, false);
        SpriteRenderer glowRenderer = glow.AddComponent<SpriteRenderer>();
        glowRenderer.sprite = circleSprite;
        glowRenderer.color = new Color(color.r, color.g, color.b, 0.32f);
        glowRenderer.sortingOrder = 3;
        glow.transform.localScale = Vector3.one * 1.45f;

        holes[rarity] = glowRenderer;
    }

    private IEnumerator PlayAnimation(TestRarity rarity)
    {
        isAnimating = true;
        skipRequested = false;
        skipButton.interactable = true;
        skipButton.gameObject.SetActive(true);
        marbleObject.SetActive(true);
        marbleTrail.Clear();
        marbleTrail.emitting = true;
        gachaSystem.RequestRollingSound(presentationId);
        marbleObject.transform.localScale = Vector3.one * marbleSize;
        marbleRenderer.color = new Color(0.92f, 0.96f, 1f, 1f);

        Vector3 center = visualRoot.position;
        Vector3 targetHole = HolePosition(rarity);
        float elapsed = 0f;
        float initialAngle = Random.Range(0f, Mathf.PI * 2f);
        wheelBaseLocalPosition = wheelObject.transform.localPosition;
        while (elapsed < animationDuration && !skipRequested)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / animationDuration);
            float angle = initialAngle + Mathf.PI * 2f * rotationLoops * EaseOutCubic(normalized);
            float radius = Mathf.Lerp(startRadius, endRadius, Mathf.SmoothStep(0f, 1f, normalized));
            Vector3 position = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), -0.05f) * radius;

            if (normalized < 0.11f)
                position = Vector3.Lerp(center + Vector3.up * 4.4f, position, normalized / 0.11f);

            if (normalized > 0.72f)
            {
                float approach = Mathf.InverseLerp(0.72f, 0.94f, normalized);
                Vector3 spiralPoint = position;
                position = Vector3.Lerp(spiralPoint, center + targetHole, Mathf.SmoothStep(0f, 1f, approach));
                position += new Vector3(Mathf.Sin(elapsed * 28f), Mathf.Cos(elapsed * 24f), 0f) * finalWobble * (1f - approach);
            }

            marbleObject.transform.position = position;
            marbleObject.transform.localScale = Vector3.one * marbleSize * (normalized > 0.94f ? Mathf.Lerp(1f, 0.05f, Mathf.InverseLerp(0.94f, 1f, normalized)) : 1f);
            wheelObject.transform.Rotate(0f, 0f, -Time.deltaTime * Mathf.Lerp(420f, 35f, normalized));
            float shakeAmount = normalized > 0.72f ? finalWobble * 0.12f * Mathf.InverseLerp(0.72f, 1f, normalized) : 0f;
            wheelObject.transform.localPosition = wheelBaseLocalPosition + new Vector3(Mathf.Sin(elapsed * 48f), Mathf.Cos(elapsed * 43f), 0f) * shakeAmount;
            yield return null;
        }

        wheelObject.transform.localPosition = wheelBaseLocalPosition;
        marbleObject.SetActive(false);
        marbleTrail.emitting = false;
        marbleTrail.Clear();
        audioSource.Stop();
        if (!skipRequested) yield return GlowHole(rarity);
        skipButton.gameObject.SetActive(false);
        SetStageActive(false);
        isAnimating = false;
        animationRoutine = null;
        int completedId = presentationId;
        presentationId = -1;
        if (gachaSystem != null) gachaSystem.CompletePullPresentation(completedId);
    }

    private IEnumerator GlowHole(TestRarity rarity)
    {
        gachaSystem.RequestHoleSound(presentationId);
        if (holeGlowDuration <= 0f) yield break;

        float duration = holeGlowDuration;
        int ringCount = 0;
        bool enhancedFlash = rarity == TestRarity.SR;
        if (rarity == TestRarity.R)
            duration *= 0.65f;
        else if (rarity == TestRarity.SSR)
        {
            ringCount = 2;
            duration += 0.3f;
        }

        activeHoleGlow = holes[rarity];
        idleHoleColor = activeHoleGlow.color;
        idleHoleScale = activeHoleGlow.transform.localScale;
        Color accent = RarityColor(rarity);
        Vector3 localOrigin = HolePosition(rarity) + new Vector3(0f, 0f, -0.2f);
        Vector3 particleOrigin = visualRoot.TransformPoint(localOrigin);
        float elapsed = 0f;
        impactFlashRenderer.transform.localPosition = localOrigin;
        impactFlashRenderer.gameObject.SetActive(true);
        while (elapsed < duration && !skipRequested)
        {
            float progress = elapsed / duration;
            float glowStrength = 1f - progress;
            float glowOpacity = enhancedFlash ? 0.98f : 0.85f;
            float glowExpansion = enhancedFlash ? 0.3f : 0.18f;
            activeHoleGlow.color = new Color(accent.r, accent.g, accent.b, Mathf.Lerp(idleHoleColor.a, glowOpacity, glowStrength));
            activeHoleGlow.transform.localScale = idleHoleScale * (1f + glowExpansion * glowStrength);
            float flashProgress = Mathf.InverseLerp(0f, enhancedFlash ? 0.72f : 0.55f, progress);
            Color flash = enhancedFlash ? Color.Lerp(accent, Color.white, 0.35f * (1f - flashProgress)) : accent;
            flash.a = (enhancedFlash ? 1f : 0.9f) * (1f - flashProgress);
            impactFlashRenderer.color = flash;
            impactFlashRenderer.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, enhancedFlash ? 1.75f : 1.35f, flashProgress);
            UpdateImpactParticles(particleOrigin, accent, ringCount, progress);
            yield return null;
            elapsed += Time.deltaTime;
        }
        ClearImpact();
    }

    private void UpdateImpactParticles(Vector3 origin, Color accent, int ringCount, float progress)
    {
        for (int ring = 0; ring < ringCount; ring++)
        {
            float wave = (progress - ring * 0.23f) / 0.67f;
            bool visible = wave >= 0f && wave < 1f;
            for (int i = 0; i < ParticlesPerRing; i++)
            {
                SpriteRenderer particle = impactParticles[ring * ParticlesPerRing + i];
                particle.gameObject.SetActive(visible);
                if (!visible) continue;

                float angle = (i + ring * 0.5f) * (2f * Mathf.PI / ParticlesPerRing);
                float radius = Mathf.Lerp(0.38f, ring == 0 ? 1.3f : 1.75f, EaseOutCubic(wave));
                particle.transform.position = origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                particle.transform.localScale = Vector3.one * Mathf.Lerp(ring == 0 ? 0.13f : 0.17f, 0.035f, wave);
                Color tint = Color.Lerp(accent, Color.white, i % 3 == 0 ? 0.65f : 0.15f);
                tint.a = 1f - wave;
                particle.color = tint;
            }
        }
    }

    private void ClearImpact()
    {
        if (activeHoleGlow != null)
        {
            activeHoleGlow.color = idleHoleColor;
            activeHoleGlow.transform.localScale = idleHoleScale;
            activeHoleGlow = null;
        }
        if (impactFlashRenderer != null) impactFlashRenderer.gameObject.SetActive(false);
        foreach (SpriteRenderer particle in impactParticles)
            if (particle != null) particle.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI CreateText(Transform parent, string objectName, Vector2 anchor, Vector2 size, Vector2 position, float fontSize, Color color)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        OpeningManager.SupportJapanese(text);
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        return text;
    }

    private static Button CreateButton(Transform parent, string label, Vector2 position, Color color, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(180f, 48f);
        rect.anchoredPosition = position;
        Image image = buttonObject.GetComponent<Image>();
        image.color = color;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        TextMeshProUGUI text = CreateText(buttonObject.transform, "Label", new Vector2(0.5f, 0.5f), rect.sizeDelta, Vector2.zero, 20f, Color.white);
        text.text = label;
        text.raycastTarget = false;
        return button;
    }

    private static Sprite CreatePixelSprite()
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
    }

    private static Material CreateGlowMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader) { color = color };
        return material;
    }

    private static Sprite CreateCircleSprite(int resolution)
    {
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color[] pixels = new Color[resolution * resolution];
        float center = (resolution - 1) * 0.5f;
        float radius = resolution * 0.5f - 1f;
        float radiusSquared = radius * radius;
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float dx = x - center;
                float dy = y - center;
                pixels[y * resolution + x] = dx * dx + dy * dy <= radiusSquared ? Color.white : Color.clear;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
    }
}

}
