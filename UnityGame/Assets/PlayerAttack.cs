using System;
using System.Collections;
using UnityEngine;
using WordRpg.Magic;

/// <summary>
/// Drives charge, projectile and impact effects. Assign the three prefab slots
/// in the Inspector to use authored effects; the pixel fireball is a fallback.
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    [Header("Effect Prefabs (optional)")]
    [Tooltip("Shown beside the caster while the player types a correct word prefix.")]
    public GameObject chargeEffectPrefab;
    [Tooltip("Spawned at the caster and moved toward the current enemy.")]
    public GameObject projectilePrefab;
    [Tooltip("Spawned when the projectile reaches the current enemy.")]
    public GameObject impactEffectPrefab;

    [Header("Modular magic (optional)")]
    public MagicVisualProfile magicProfile;
    public Transform magicSpawnPoint;
    public WordRpg.Presentation.GothicMagePresentation characterPresentation;
    private Vector3 MagicOrigin => magicSpawnPoint != null ? magicSpawnPoint.position : transform.position + handOffset;
    private MagicVisualSettings castMagic;
    private bool usingCastMagic;
    private PixelMagicEffect chargePixels;
    private bool magicInitialized;
    private float chargeProgress;

    public void ConfigureMagic(MagicVisualProfile profile)
    {
        if (!magicInitialized)
        {
            magicProfile = profile;
            return;
        }
        if (magicProfile == profile && chargeVisual != null)
        {
            if (profile != null && magicSpawnPoint != null)
            {
                chargeVisual.transform.SetParent(magicSpawnPoint, false);
                chargeVisual.transform.localPosition = Vector3.zero;
            }
            return;
        }
        magicProfile = profile;
        if (chargeVisual != null)
        {
            chargeVisual.SetActive(false);
            Destroy(chargeVisual);
        }
        chargePixels = null;
        float retainedProgress = chargeProgress;
        CreateChargeVisual();
        SetCharge(retainedProgress);
    }

    [Header("Staff attack audio")]
    [Tooltip("Existing SE source supplying master volume, mute and mixer routing.")]
    public AudioSource attackAudioSource;
    [InspectorName("Flight Sound")] public AudioClip launchSE;
    [InspectorName("Explosion Sound")] public AudioClip impactSE;
    [InspectorName("Flight Volume"), Range(0f, 1f)] public float launchVolume = 0.75f;
    [InspectorName("Explosion Volume"), Range(0f, 1f)] public float impactVolume = 0.8f;

    private AudioSource flightSource;
    private AudioSource explosionSource;
    private bool audioPaused;
    private bool impactPlayedForCast;

    public void PlayImpactSound()
    {
        AudioClip sound = usingCastMagic && castMagic.impactSound != null ? castMagic.impactSound : impactSE;
        if (!castActive || impactPlayedForCast || sound == null || explosionSource == null) return;
        impactPlayedForCast = true;
        SyncAudioSettings();
        explosionSource.PlayOneShot(sound);
        if (audioPaused) explosionSource.Pause();
    }

    public void SetAudioPaused(bool paused)
    {
        if (audioPaused == paused) return;
        audioPaused = paused;
        SyncAudioSettings();
        if (paused)
        {
            if (flightSource != null) flightSource.Pause();
            if (explosionSource != null) explosionSource.Pause();
        }
        else
        {
            if (flightSource != null) flightSource.UnPause();
            if (explosionSource != null) explosionSource.UnPause();
        }
    }

    private void LateUpdate() => SyncAudioSettings();

    private void SyncAudioSettings()
    {
        ConfigureAudioSource(flightSource, launchVolume);
        ConfigureAudioSource(explosionSource, impactVolume);
    }

    private void ConfigureAudioSource(AudioSource source, float individualVolume)
    {
        if (source == null) return;
        source.volume = individualVolume * (attackAudioSource != null ? attackAudioSource.volume : 1f);
        source.mute = attackAudioSource != null && attackAudioSource.mute;
        source.outputAudioMixerGroup = attackAudioSource != null ? attackAudioSource.outputAudioMixerGroup : null;
        source.ignoreListenerVolume = attackAudioSource != null && attackAudioSource.ignoreListenerVolume;
        source.ignoreListenerPause = attackAudioSource != null && attackAudioSource.ignoreListenerPause;
    }

    private void StartFlightAudio()
    {
        AudioClip soundClip = usingCastMagic && castMagic.flightSound != null ? castMagic.flightSound : launchSE;
        if (soundClip == null) return;
        // Own this source on the projectile so destruction always terminates its sound.
        GameObject sound = new GameObject("Flight Audio");
        sound.transform.SetParent(activeProjectile.transform, false);
        flightSource = sound.AddComponent<AudioSource>();
        flightSource.playOnAwake = false;
        flightSource.loop = true;
        flightSource.clip = soundClip;
        ConfigureAudioSource(flightSource, launchVolume);
        flightSource.Play();
        if (audioPaused) flightSource.Pause();
    }

    private void StopFlightAudio()
    {
        if (flightSource != null) flightSource.Stop();
        flightSource = null;
    }

    [Header("Charge visual")]
    public Vector3 handOffset = new Vector3(1.15f, 0.65f, 0f);
    [Min(0f)] public float minChargeScale = 0.22f;
    [Min(0f)] public float maxChargeScale = 0.82f;
    [Min(0f)] public float chargePrefabScale = 1f;
    public Color fireCoreColor = new Color(1f, 0.88f, 0.3f, 1f);
    public Color fireGlowColor = new Color(1f, 0.22f, 0.02f, 0.42f);

    [Header("Fireball")]
    [Min(0f)] public float castDuration = 0.18f;
    [Min(0.1f)] public float projectileSpeed = 18f;
    [Min(0.01f)] public float impactDistance = 0.22f;
    [Min(0f)] public float impactDuration = 0.25f;
    [Tooltip("Enable only for effects that should spin while flying. Sprite-sheet animations normally leave this off.")]
    public bool rotateProjectile;
    [Min(0f)] public float projectilePrefabScale = 1f;
    [Min(0f)] public float impactPrefabScale = 1f;

    [Header("Damage feedback")]
    [Min(0f)] public float hitRecoilDistance = 0.18f;
    [Min(0.01f)] public float hitFeedbackDuration = 0.2f;
    public Color damageFlashColor = new Color(1f, 0.35f, 0.35f, 1f);

    private Sprite circleSprite;
    private Sprite shockwaveSprite;
    private GameObject chargeVisual;
    private SpriteRenderer chargeCore;
    private SpriteRenderer chargeGlow;
    private SpriteRenderer characterRenderer;
    private Color characterBaseColor = Color.white;
    private Coroutine castRoutine;
    private GameObject activeProjectile;
    private GameObject activeImpact;
    private GameObject activeShockwave;
    private bool castActive;
    private Vector3 damageOrigin;
    public bool IsCasting => castActive;

    public void CancelCast()
    {
        castActive = false;
        StopFlightAudio();
        if (explosionSource != null) explosionSource.Stop();
        if (castRoutine != null) StopCoroutine(castRoutine);
        castRoutine = null;
        if (activeProjectile != null) Destroy(activeProjectile);
        if (activeImpact != null) Destroy(activeImpact);
        if (activeShockwave != null) Destroy(activeShockwave);
        activeProjectile = null;
        activeImpact = null;
        activeShockwave = null;
        SetCharge(0f);
    }

    public void CancelCombat()
    {
        CancelCast();
        audioPaused = false;
        if (damageFeedbackRoutine != null)
        {
            StopCoroutine(damageFeedbackRoutine);
            transform.position = damageOrigin;
            damageFeedbackRoutine = null;
        }
        if (characterRenderer != null) characterRenderer.color = characterBaseColor;
        if (characterPresentation != null) characterPresentation.CancelVisual();
    }

    private Coroutine damageFeedbackRoutine;

    private void Awake()
    {
        if (characterPresentation == null) characterPresentation = GetComponent<WordRpg.Presentation.GothicMagePresentation>();
        characterRenderer = characterPresentation != null ? characterPresentation.body : GetComponent<SpriteRenderer>();
        if (characterRenderer != null) characterBaseColor = characterRenderer.color;
        if (chargeEffectPrefab == null || projectilePrefab == null || impactEffectPrefab == null)
            circleSprite = CreatePixelCircleSprite();
        shockwaveSprite = CreatePixelCircleSprite(true);
        GameObject sound = new GameObject("Staff Explosion Audio");
        sound.transform.SetParent(transform, false);
        explosionSource = sound.AddComponent<AudioSource>();
        explosionSource.playOnAwake = false;
        ConfigureAudioSource(explosionSource, impactVolume);
        CreateChargeVisual();
        SetCharge(0f);
        magicInitialized = true;
    }

    private void OnDisable()
    {
        CancelCombat();
    }

    /// <summary>Updates the persistent charge sphere beside the caster.</summary>
    public void SetCharge(float progress)
    {
        chargeProgress = Mathf.Clamp01(progress);
        if (characterPresentation != null) characterPresentation.SetCharge(progress);
        if (chargeVisual == null) return;
        progress = Mathf.Clamp01(progress);
        if (chargePixels != null)
        {
            chargeVisual.SetActive(progress > 0f);
            chargePixels.SetCharge(progress);
            return;
        }
        chargeVisual.SetActive(progress > 0f);
        if (progress <= 0f) return;

        float pulse = 1f + Mathf.Sin(Time.time * 12f) * 0.08f * progress;
        float size = Mathf.Lerp(minChargeScale, maxChargeScale, progress) * pulse;
        chargeVisual.transform.localScale = Vector3.one * size * chargePrefabScale;
        if (chargeCore != null)
        {
            chargeCore.color = Color.Lerp(new Color(1f, 0.5f, 0.05f, 1f), fireCoreColor, progress);
            chargeGlow.color = new Color(fireGlowColor.r, fireGlowColor.g, fireGlowColor.b, Mathf.Lerp(0.12f, fireGlowColor.a, progress));
        }
    }

    public void CastAt(Transform target, Action onHit, Action onCanceled = null)
    {
        if (castActive) return;
        if (characterPresentation != null && characterPresentation.IsDead) { onCanceled?.Invoke(); return; }
        if (!isActiveAndEnabled || target == null || !target.gameObject.activeInHierarchy)
        {
            onCanceled?.Invoke();
            return;
        }
        usingCastMagic = magicProfile != null;
        castMagic = usingCastMagic ? magicProfile.settings : default;
        castActive = true;
        impactPlayedForCast = false;
        if (characterPresentation != null) characterPresentation.PlayCast(castDuration);
        castRoutine = StartCoroutine(CastRoutine(target, onHit, onCanceled));
    }

    // Retains compatibility with old animation-event or button bindings.
    public void Attack() => CastAt(null, null);

    /// <summary>Plays a short player hit flash and recoil when an enemy attack lands.</summary>
    public Coroutine PlayDamageFeedback()
    {
        if (characterPresentation != null) characterPresentation.PlayHit();
        if (damageFeedbackRoutine != null)
        {
            StopCoroutine(damageFeedbackRoutine);
            transform.position = damageOrigin;
        }
        damageOrigin = transform.position;
        damageFeedbackRoutine = StartCoroutine(DamageFeedbackRoutine());
        return damageFeedbackRoutine;
    }

    private IEnumerator DamageFeedbackRoutine()
    {
        Vector3 originalPosition = transform.position;
        Color originalColor = characterRenderer != null ? characterRenderer.color : characterBaseColor;
        Vector3 recoilPosition = originalPosition + Vector3.left * hitRecoilDistance;

        if (characterRenderer != null) characterRenderer.color = damageFlashColor;
        yield return MoveOverTime(originalPosition, recoilPosition, hitFeedbackDuration * 0.35f);
        if (characterRenderer != null) characterRenderer.color = originalColor;
        yield return MoveOverTime(recoilPosition, originalPosition, hitFeedbackDuration * 0.65f);
        damageFeedbackRoutine = null;
    }

    private IEnumerator CastRoutine(Transform target, Action onHit, Action onCanceled)
    {
        yield return new WaitForSeconds(castDuration);
        SetCharge(0f);

        if (target == null || !target.gameObject.activeInHierarchy)
        {
            CancelCast();
            onCanceled?.Invoke();
            yield break;
        }

        activeProjectile = CreateFireball(MagicOrigin);
        StartFlightAudio();
        while (target != null && target.gameObject.activeInHierarchy &&
            activeProjectile != null && activeProjectile.activeInHierarchy)
        {
            PixelMagicEffect pixels = activeProjectile.GetComponent<PixelMagicEffect>();
            if (pixels != null) pixels.SetDirection(target.position - activeProjectile.transform.position);
            activeProjectile.transform.position = Vector3.MoveTowards(
                activeProjectile.transform.position, target.position, projectileSpeed * Time.deltaTime);
            if (!usingCastMagic && rotateProjectile)
                activeProjectile.transform.Rotate(0f, 0f, -720f * Time.deltaTime);
            if (Vector3.Distance(activeProjectile.transform.position, target.position) <= impactDistance)
                break;
            yield return null;
        }

        if (target == null || !target.gameObject.activeInHierarchy ||
            activeProjectile == null || !activeProjectile.activeInHierarchy)
        {
            CancelCast();
            onCanceled?.Invoke();
            yield break;
        }

        StopFlightAudio();
        Vector3 impactPosition = target.position;
        Destroy(activeProjectile);
        activeProjectile = null;
        // The callback is consumed at contact, before the visual impact finishes.
        onHit?.Invoke();
        if (!castActive) yield break;
        yield return PlayImpact(impactPosition);
        castActive = false;
        castRoutine = null;
    }

    private void CreateChargeVisual()
    {
        if (magicProfile != null)
        {
            chargeVisual = PixelMagicEffect.Create(magicProfile.settings, MagicVisualStage.Charge);
            chargeVisual.transform.SetParent(magicSpawnPoint != null ? magicSpawnPoint : transform, false);
            chargeVisual.transform.localPosition = magicSpawnPoint != null ? Vector3.zero : handOffset;
            chargePixels = chargeVisual.GetComponent<PixelMagicEffect>();
            SpriteRenderer chargeRenderer = chargeVisual.GetComponentInChildren<SpriteRenderer>();
            if (chargeRenderer != null && characterRenderer != null)
            {
                chargeRenderer.sortingLayerID = characterRenderer.sortingLayerID;
                chargeRenderer.sortingOrder = characterRenderer.sortingOrder + 2; // Staff uses character order + 1 in the same SortingGroup.
            }
            return;
        }
        if (chargeEffectPrefab != null)
        {
            chargeVisual = Instantiate(chargeEffectPrefab, transform);
            chargeVisual.name = "Magic Charge (Prefab)";
            chargeVisual.transform.localPosition = handOffset;
            chargeVisual.transform.localRotation = Quaternion.identity;
            return;
        }

        chargeVisual = new GameObject("Magic Charge");
        chargeVisual.transform.SetParent(transform, false);
        chargeVisual.transform.localPosition = handOffset;
        chargeGlow = CreateCircle("Glow", chargeVisual.transform, fireGlowColor, 8);
        chargeCore = CreateCircle("Core", chargeVisual.transform, fireCoreColor, 9);
        chargeGlow.transform.localScale = Vector3.one * 1.8f;
    }

    private GameObject CreateFireball(Vector3 position)
    {
        if (usingCastMagic)
        {
            GameObject magic = PixelMagicEffect.Create(castMagic, MagicVisualStage.Flight);
            magic.transform.position = position;
            return magic;
        }
        if (projectilePrefab != null)
        {
            GameObject projectile = Instantiate(projectilePrefab, position, Quaternion.identity);
            projectile.name = "Projectile (Prefab)";
            projectile.transform.localScale *= projectilePrefabScale;
            return projectile;
        }

        GameObject fireball = new GameObject("Fireball");
        fireball.transform.position = position;
        fireball.transform.localScale = Vector3.one * maxChargeScale;
        CreateCircle("Glow", fireball.transform, fireGlowColor, 8).transform.localScale = Vector3.one * 1.8f;
        CreateCircle("Core", fireball.transform, fireCoreColor, 9);
        return fireball;
    }

    private IEnumerator PlayImpact(Vector3 position)
    {
        if (usingCastMagic)
        {
            activeImpact = PixelMagicEffect.Create(castMagic, MagicVisualStage.Impact);
            activeImpact.transform.position = position;
            if (castMagic.shakeStrength > 0f)
                activeImpact.AddComponent<PixelCameraImpulse>().Initialize(castMagic);
            yield return new WaitForSeconds(castMagic.impactLifetime);
            Destroy(activeImpact);
            activeImpact = null;
            yield break;
        }
        activeShockwave = new GameObject("Magic Shockwave");
        activeShockwave.transform.position = position;
        SpriteRenderer wave = activeShockwave.AddComponent<SpriteRenderer>();
        wave.sprite = shockwaveSprite;
        wave.sortingOrder = 12;
        SpriteRenderer glow = null;
        SpriteRenderer core = null;

        if (impactEffectPrefab != null)
        {
            activeImpact = Instantiate(impactEffectPrefab, position, Quaternion.identity);
            activeImpact.name = "Impact (Prefab)";
            activeImpact.transform.localScale *= impactPrefabScale;
        }
        else
        {
            activeImpact = new GameObject("Fireball Impact");
            activeImpact.transform.position = position;
            glow = CreateCircle("Glow", activeImpact.transform, fireGlowColor, 10);
            core = CreateCircle("Core", activeImpact.transform, fireCoreColor, 11);
        }

        float elapsed = 0f;
        while (elapsed < impactDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, impactDuration));
            activeShockwave.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.8f, t);
            wave.color = new Color(fireCoreColor.r, fireCoreColor.g, fireCoreColor.b, 1f - t);
            if (glow != null)
            {
                activeImpact.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.2f, t);
                glow.color = new Color(fireGlowColor.r, fireGlowColor.g, fireGlowColor.b, (1f - t) * fireGlowColor.a);
                core.color = new Color(fireCoreColor.r, fireCoreColor.g, fireCoreColor.b, 1f - t);
            }
            yield return null;
        }
        Destroy(activeImpact);
        Destroy(activeShockwave);
        activeImpact = null;
        activeShockwave = null;
    }

    private IEnumerator MoveOverTime(Vector3 from, Vector3 to, float duration)
    {
        if (duration <= 0f) { transform.position = to; yield break; }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            transform.position = Vector3.LerpUnclamped(from, to, progress);
            yield return null;
        }
        transform.position = to;
    }

    private SpriteRenderer CreateCircle(string objectName, Transform parent, Color color, int sortingOrder)
    {
        GameObject visual = new GameObject(objectName);
        visual.transform.SetParent(parent, false);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = circleSprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static Sprite CreatePixelCircleSprite(bool ring = false)
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color clear = new Color(1f, 1f, 1f, 0f);
        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
            texture.SetPixel(x, y, distance <= radius && (!ring || distance >= radius * 0.78f) ? Color.white : clear);
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
