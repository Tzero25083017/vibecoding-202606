using System;
using System.Collections;
using UnityEngine;

/// <summary>Moves the enemy and supplies lightweight combat feedback without requiring an Animator.</summary>
public class EnemyMove : MonoBehaviour
{
    [Header("Approach")]
    public Transform hitZone; // Retained for serialized compatibility.
    public Transform attackTarget;
    public Vector3 attackOffset = new Vector3(1.5f, 0f, 0f);
    private Vector3 destination;
    [Min(0.1f)] public float arriveTime = 5f;
    public Vector3 spawnPosition = new Vector3(5.5f, -1.5f, 0f);

    [Header("Combat feedback")]
    [Min(0f)] public float hitRecoilDistance = 0.3f;
    [Min(0.01f)] public float hitFeedbackDuration = 0.22f;
    [Min(0f)] public float attackLungeDistance = 0.45f;
    [Min(0.01f)] public float attackLungeDuration = 0.16f;
    [Min(0.01f)] public float deathDuration = 0.38f;
    [Min(0f)] public float healthBarHeight = 1.1f;

    private Vector3 startPos;
    private Vector3 baseScale;
    private Vector3 normalScale;
    private Sprite normalSprite;
    private Animator appearanceAnimator;
    private bool normalAnimatorEnabled;
    private float timer;
    public enum BehaviourState { Idle, Approaching, WaitingForHit, Knockback, Dead }
    public BehaviourState State { get; private set; }
    [Min(0.01f)] public float knockbackDuration = 0.3f;
    private SpriteRenderer spriteRenderer;
    private Color baseColor = Color.white;

    private Transform healthBarRoot;
    private Transform healthBarFill;
    private float targetHealthRatio = 1f;
    private float shownHealthRatio = 1f;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
        baseScale = transform.localScale;
        normalScale = baseScale;
        normalSprite = spriteRenderer != null ? spriteRenderer.sprite : null;
        appearanceAnimator = GetComponent<Animator>();
        normalAnimatorEnabled = appearanceAnimator != null && appearanceAnimator.enabled;
        startPos = transform.position;
        CreateHealthBar();
    }

    public void SetAppearance(Sprite bossSprite,float relativeHeight)
    {
        if (spriteRenderer == null) return;
        // Only static Bosses disable the normal enemy Animator; normal spawns restore it.
        bool boss = bossSprite != null;
        if (appearanceAnimator != null) appearanceAnimator.enabled = !boss && normalAnimatorEnabled;
        spriteRenderer.sprite = boss ? bossSprite : normalSprite;
        float ratio = boss && normalSprite != null && bossSprite.bounds.size.y > 0
            ? normalSprite.bounds.size.y / bossSprite.bounds.size.y * Mathf.Clamp(relativeHeight,1.5f,2f) : 1f;
        baseScale = normalScale * ratio;
        RestoreVisuals();
        if (healthBarRoot != null)
        {
            // Keep the bar readable when the Boss sprite uses a different pixels-per-unit scale.
            healthBarRoot.localScale = new Vector3(1.15f/ratio,.12f/ratio,1f);
            healthBarRoot.localPosition = Vector3.up * healthBarHeight / ratio * (boss ? Mathf.Clamp(relativeHeight,1.5f,2f) : 1f);
        }
    }

    private void OnEnable() => RestoreVisuals();

    private void Update()
    {
        if (State == BehaviourState.Approaching && Time.timeScale > 0f)
        {
            timer = Mathf.Min(timer + Time.deltaTime, arriveTime);
            float progress = timer / arriveTime;
            transform.position = Vector3.Lerp(startPos, destination, progress);
            if (progress >= 1f) State = BehaviourState.WaitingForHit;
        }

        shownHealthRatio = Mathf.MoveTowards(shownHealthRatio, targetHealthRatio, Time.deltaTime * 2.8f);
        UpdateHealthBar();
    }

    public void ResetMove()
    {
        RestoreVisuals();
        transform.position = startPos;
        destination = attackTarget != null ? attackTarget.position + attackOffset : startPos;
        destination.z = startPos.z;
        timer = 0f;
        State = BehaviourState.Approaching;
    }

    public float RemainingApproachTime => Mathf.Max(0f, arriveTime - timer);

    public void StopMove()
    {
        if (State == BehaviourState.Approaching) State = BehaviourState.WaitingForHit;
    }

    public void ReturnToStart()
    {
        State = BehaviourState.Idle;
        transform.position = startPos;
        RestoreVisuals();
    }

    private void OnDisable() => ReturnToStart();

    public void SetHealth(double current, double maximum)
    {
        targetHealthRatio = maximum <= 0 ? 0f : Mathf.Clamp01((float)(current / maximum));
        if (healthBarRoot != null) healthBarRoot.gameObject.SetActive(current > 0);
    }

    public IEnumerator PlayHitFeedback()
    {
        State = BehaviourState.Knockback;
        Vector3 impactPosition = transform.position;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, knockbackDuration);
        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        while (elapsed < duration && State == BehaviourState.Knockback)
        {
            yield return null;
            if (State != BehaviourState.Knockback) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            transform.position = Vector3.Lerp(impactPosition, startPos, eased);
            if (spriteRenderer != null)
                spriteRenderer.color = Color.Lerp(Color.white, baseColor, t);
        }
        if (State != BehaviourState.Knockback) yield break;
        transform.position = startPos;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
        State = BehaviourState.Idle;
    }

    public IEnumerator PlayAttackFeedback(Action onStrike)
    {
        StopMove();
        onStrike?.Invoke();
        ReturnToStart();
        yield break;
    }

    public IEnumerator PlayDefeatFeedback()
    {
        State = BehaviourState.Dead;
        targetHealthRatio = 0f;
        if (healthBarRoot != null) healthBarRoot.gameObject.SetActive(false);

        Color fromColor = spriteRenderer != null ? spriteRenderer.color : baseColor;
        Vector3 fromScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < deathDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / deathDuration);
            transform.localScale = Vector3.Lerp(fromScale, Vector3.zero, progress);
            if (spriteRenderer != null)
            {
                Color color = fromColor;
                color.a = Mathf.Lerp(fromColor.a, 0f, progress);
                spriteRenderer.color = color;
            }
            yield return null;
        }
        gameObject.SetActive(false);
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

    private void RestoreVisuals()
    {
        transform.localScale = baseScale;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
    }

    private void CreateHealthBar()
    {
        GameObject root = new GameObject("Enemy Health Bar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.up * healthBarHeight;
        healthBarRoot = root.transform;

        Sprite pixel = CreatePixelSprite();
        SpriteRenderer background = root.AddComponent<SpriteRenderer>();
        background.sprite = pixel;
        background.color = new Color(0.08f, 0.04f, 0.05f, 0.9f);
        background.sortingOrder = 20;
        root.transform.localScale = new Vector3(1.15f, 0.12f, 1f);

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(root.transform, false);
        SpriteRenderer fillRenderer = fill.AddComponent<SpriteRenderer>();
        fillRenderer.sprite = pixel;
        fillRenderer.color = new Color(0.9f, 0.18f, 0.12f, 1f);
        fillRenderer.sortingOrder = 21;
        healthBarFill = fill.transform;
        UpdateHealthBar();
    }

    private void UpdateHealthBar()
    {
        if (healthBarFill == null) return;
        healthBarFill.localScale = new Vector3(shownHealthRatio, 0.7f, 1f);
        healthBarFill.localPosition = new Vector3((shownHealthRatio - 1f) * 0.5f, 0f, -0.01f);
    }

    private static Sprite CreatePixelSprite()
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.name = "Runtime Health Bar Pixel";
        texture.filterMode = FilterMode.Point;
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
    }
}
