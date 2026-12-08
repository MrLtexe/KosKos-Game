using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Geri sarma sırasında kaset/VHS görsel kaplamasını (tarama çizgileri, tracking şeridi, << REW sayacı)
// ve hıza duyarlı kaset sarma + mekanik tık seslerini çalışma zamanında otomatik yönetir.
[RequireComponent(typeof(RewindManager))]
public class RewindPresentation : MonoBehaviour
{
    [Header("Görsel Ayarları (VHS / Kaset)")]
    [Tooltip("Geri sarma sırasında ekran üstü VHS/kaset efektleri gösterilsin mi?")]
    [SerializeField] private bool enableVisualOverlay = true;

    [Tooltip("Ekran geneline uygulanan hafif kaset renk tonu.")]
    [SerializeField] private Color tintColor = new Color(0.05f, 0.09f, 0.18f, 0.22f);

    [Tooltip("Yatay tarama çizgilerinin (scanline) rengi ve yoğunluğu.")]
    [SerializeField] private Color scanlineColor = new Color(0f, 0f, 0f, 0.20f);

    [Tooltip("Ekranda kayan kaset parazit/tracking şeritlerinin rengi.")]
    [SerializeField] private Color trackingBarColor = new Color(0.8f, 0.92f, 1f, 0.14f);

    [Tooltip("Tarama çizgilerinin dikey kayma hızı.")]
    [SerializeField] private float scanlineScrollSpeed = 2.5f;

    [Tooltip("Görsel katmanın açılış (fade-in) süresi (sn).")]
    [SerializeField] private float fadeInDuration = 0.08f;

    [Tooltip("Görsel katmanın kapanış (fade-out) süresi (sn).")]
    [SerializeField] private float fadeOutDuration = 0.14f;

    [Tooltip("Üst orta kısımda << REW göstergesi ve geri akan süre sayılsın mı?")]
    [SerializeField] private bool showRewindBadge = true;

    [Header("Ses Ayarları")]
    [Tooltip("Geri sarma sırasında kaset motoru ve tık sesleri çalınsın mı?")]
    [SerializeField] private bool enableAudio = true;

    [Tooltip("Opsiyonel: Sarma boyunca döngüde çalacak özel ses klibi (boşsa prosedürel kaset sesi üretilir).")]
    [SerializeField] private AudioClip rewindLoopClip;

    [Tooltip("Opsiyonel: Sarma başlarken çalacak mekanik tık sesi.")]
    [SerializeField] private AudioClip rewindStartClickClip;

    [Tooltip("Opsiyonel: Sarma bitince çalacak mekanik play/tık sesi.")]
    [SerializeField] private AudioClip rewindEndClickClip;

    [Tooltip("Özel ses klipleri atanmamışsa koddan hafif kaset sesi üretilsin mi?")]
    [SerializeField] private bool useProceduralAudioFallback = true;

    [Tooltip("Sarma motoru döngü sesinin yüksekliği.")]
    [Range(0f, 1f)]
    [SerializeField] private float loopVolume = 0.4f;

    [Tooltip("Başlangıç/bitiş mekanik tık seslerinin yüksekliği.")]
    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = 0.55f;

    [Tooltip("Yavaş sarma anındaki en düşük ses perdesi (pitch).")]
    [SerializeField] private float minPitch = 0.85f;

    [Tooltip("Hızlı sarma anındaki en yüksek ses perdesi (pitch).")]
    [SerializeField] private float maxPitch = 1.65f;

    [Tooltip("Maksimum ses perdesine ulaşmak için referans sarma hız çarpanı.")]
    [SerializeField] private float referenceSpeedForMaxPitch = 10f;

    private const float ReferenceHeight = 1080f;
    private const float ScanlineRepeatY = 270f;
    private const float BlinkInterval = 0.22f;

    private RewindManager manager;

    // Görsel katman bileşenleri
    private GameObject overlayRoot;
    private Canvas overlayCanvas;
    private CanvasGroup canvasGroup;
    private RawImage scanlineImage;
    private RectTransform trackingBarA;
    private RectTransform trackingBarB;
    private Image trackingBarAImage;
    private Image trackingBarBImage;
    private TextMeshProUGUI badgeText;
    private Texture2D scanlineTexture;

    // Ses bileşenleri
    private AudioSource loopSource;
    private AudioSource sfxSource;
    private AudioClip generatedLoopClip;
    private AudioClip generatedClickClip;

    // Durum
    private bool isPresenting;
    private bool fadingOut;
    private float fadeTimer;
    private float targetPitch = 1f;
    private float trackingPosA = 200f;
    private float trackingPosB = -350f;
    private float blinkTimer;
    private bool blinkOn = true;
    private int lastShownTenths = -1;
    private bool lastShownBlink = true;
    private float currentDisplayTime;
    private bool audioPausedByTimescale;

    private void Awake()
    {
        manager = GetComponent<RewindManager>();

        if (enableVisualOverlay)
        {
            BuildOverlayUI();
        }

        if (enableAudio)
        {
            SetupAudio();
        }
    }

    private void OnEnable()
    {
        if (manager == null) return;
        manager.RewindStarted += OnRewindStarted;
        manager.RewindProgress += OnRewindProgress;
        manager.RewindFinished += OnRewindFinished;
    }

    private void OnDisable()
    {
        if (manager != null)
        {
            manager.RewindStarted -= OnRewindStarted;
            manager.RewindProgress -= OnRewindProgress;
            manager.RewindFinished -= OnRewindFinished;
        }

        StopAllAudio();
        isPresenting = false;
        fadingOut = false;
        if (overlayCanvas != null) overlayCanvas.enabled = false;
        if (canvasGroup != null) canvasGroup.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (scanlineTexture != null) Destroy(scanlineTexture);
        if (generatedLoopClip != null) Destroy(generatedLoopClip);
        if (generatedClickClip != null) Destroy(generatedClickClip);
        if (overlayRoot != null) Destroy(overlayRoot);
    }

    private void Update()
    {
        if (!isPresenting && !fadingOut) return;

        bool paused = Time.timeScale <= 0f;
        HandleAudioPause(paused);
        if (paused) return;

        float dt = Time.unscaledDeltaTime;

        if (isPresenting)
        {
            fadeTimer += dt;
            float alpha = fadeInDuration > 0f ? Mathf.Clamp01(fadeTimer / fadeInDuration) : 1f;
            if (canvasGroup != null) canvasGroup.alpha = alpha;

            UpdateVisualEffects(dt);

            if (enableAudio && loopSource != null && loopSource.isPlaying)
            {
                loopSource.pitch = Mathf.MoveTowards(loopSource.pitch, targetPitch, dt * 8f);
            }
        }
        else if (fadingOut)
        {
            fadeTimer += dt;
            float alpha = fadeOutDuration > 0f ? 1f - Mathf.Clamp01(fadeTimer / fadeOutDuration) : 0f;
            if (canvasGroup != null) canvasGroup.alpha = alpha;

            if (alpha <= 0f)
            {
                fadingOut = false;
                if (overlayCanvas != null) overlayCanvas.enabled = false;
            }
        }
    }

    private void OnRewindStarted()
    {
        isPresenting = true;
        fadingOut = false;
        fadeTimer = 0f;
        blinkTimer = 0f;
        blinkOn = true;
        lastShownTenths = -1;
        lastShownBlink = true;
        targetPitch = minPitch;
        currentDisplayTime = manager != null ? manager.SegmentStartLevelElapsed : 0f;

        if (enableVisualOverlay && overlayCanvas != null)
        {
            overlayCanvas.enabled = true;
            if (canvasGroup != null) canvasGroup.alpha = fadeInDuration > 0f ? 0f : 1f;
        }

        if (enableAudio)
        {
            AudioClip startClick = rewindStartClickClip != null ? rewindStartClickClip : generatedClickClip;
            if (sfxSource != null && startClick != null && clickVolume > 0f)
            {
                sfxSource.PlayOneShot(startClick, clickVolume);
            }

            AudioClip loopClip = rewindLoopClip != null ? rewindLoopClip : generatedLoopClip;
            if (loopSource != null && loopClip != null && loopVolume > 0f)
            {
                loopSource.clip = loopClip;
                loopSource.volume = loopVolume;
                loopSource.pitch = minPitch;
                loopSource.Play();
                audioPausedByTimescale = false;
            }
        }
    }

    private void OnRewindProgress(float progress01, float targetRecordedTime, float instantSpeed)
    {
        float baseElapsed = manager != null ? manager.SegmentStartLevelElapsed : 0f;
        currentDisplayTime = baseElapsed + Mathf.Max(0f, targetRecordedTime);

        float speedRatio = referenceSpeedForMaxPitch > 0f
            ? Mathf.Clamp01(instantSpeed / referenceSpeedForMaxPitch)
            : 0f;
        targetPitch = Mathf.Lerp(minPitch, maxPitch, speedRatio);

        RefreshBadgeText();
    }

    private void OnRewindFinished()
    {
        isPresenting = false;
        StopLoopAudio();

        if (enableAudio)
        {
            AudioClip endClick = rewindEndClickClip != null ? rewindEndClickClip : generatedClickClip;
            if (sfxSource != null && endClick != null && clickVolume > 0f)
            {
                sfxSource.PlayOneShot(endClick, clickVolume);
            }
        }

        if (enableVisualOverlay && overlayCanvas != null)
        {
            if (badgeText != null)
            {
                badgeText.text = $"> PLAY  {LevelHud.FormatTime(currentDisplayTime)}";
            }

            if (fadeOutDuration > 0f)
            {
                fadingOut = true;
                fadeTimer = 0f;
            }
            else
            {
                fadingOut = false;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
                overlayCanvas.enabled = false;
            }
        }
    }

    private void UpdateVisualEffects(float dt)
    {
        if (scanlineImage != null)
        {
            Rect uv = scanlineImage.uvRect;
            uv.y = Mathf.Repeat(uv.y + scanlineScrollSpeed * dt, 1f);
            scanlineImage.uvRect = uv;
        }

        float halfHeight = ReferenceHeight * 0.5f + 40f;
        if (trackingBarA != null)
        {
            trackingPosA -= dt * 1150f;
            if (trackingPosA < -halfHeight) trackingPosA = halfHeight;
            trackingBarA.anchoredPosition = new Vector2(0f, trackingPosA);
            if (trackingBarAImage != null)
            {
                Color c = trackingBarColor;
                c.a = trackingBarColor.a * (0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 27f));
                trackingBarAImage.color = c;
            }
        }

        if (trackingBarB != null)
        {
            trackingPosB += dt * 780f;
            if (trackingPosB > halfHeight) trackingPosB = -halfHeight;
            trackingBarB.anchoredPosition = new Vector2(0f, trackingPosB);
            if (trackingBarBImage != null)
            {
                Color c = trackingBarColor;
                c.a = trackingBarColor.a * 0.65f * (0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * 19f));
                trackingBarBImage.color = c;
            }
        }

        blinkTimer += dt;
        if (blinkTimer >= BlinkInterval)
        {
            blinkTimer -= BlinkInterval;
            blinkOn = !blinkOn;
            RefreshBadgeText();
        }
    }

    private void RefreshBadgeText()
    {
        if (badgeText == null || !isPresenting) return;

        int tenths = (int)(currentDisplayTime * 10f);
        if (tenths == lastShownTenths && blinkOn == lastShownBlink) return;

        lastShownTenths = tenths;
        lastShownBlink = blinkOn;
        string prefix = blinkOn ? "<< REW" : "   REW";
        badgeText.text = $"{prefix}  {LevelHud.FormatTime(currentDisplayTime)}";
    }

    private void BuildOverlayUI()
    {
        overlayRoot = new GameObject("RewindVHSOverlay");
        overlayRoot.transform.SetParent(transform, false);

        overlayCanvas = overlayRoot.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 500;
        overlayCanvas.enabled = false;

        var scaler = overlayRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGroup = overlayRoot.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // Tam ekran kaset renk tonu
        var tintObj = CreateFullStretchObject("Tint", overlayRoot.transform);
        var tintImg = tintObj.AddComponent<Image>();
        tintImg.color = tintColor;
        tintImg.raycastTarget = false;

        // Tarama çizgileri (1x4 Repeat Texture)
        scanlineTexture = new Texture2D(1, 4, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        scanlineTexture.SetPixels(new[] { scanlineColor, Color.clear, Color.clear, Color.clear });
        scanlineTexture.Apply(false, true);

        var scanObj = CreateFullStretchObject("Scanlines", overlayRoot.transform);
        scanlineImage = scanObj.AddComponent<RawImage>();
        scanlineImage.texture = scanlineTexture;
        scanlineImage.color = Color.white;
        scanlineImage.uvRect = new Rect(0f, 0f, 1f, ScanlineRepeatY);
        scanlineImage.raycastTarget = false;

        // Kayan tracking / parazit şeritleri
        trackingBarA = CreateTrackingBar("TrackingBarA", overlayRoot.transform, 14f, out trackingBarAImage);
        trackingBarB = CreateTrackingBar("TrackingBarB", overlayRoot.transform, 7f, out trackingBarBImage);

        if (showRewindBadge)
        {
            BuildRewindBadge(overlayRoot.transform);
        }
    }

    private static GameObject CreateFullStretchObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return go;
    }

    private RectTransform CreateTrackingBar(string name, Transform parent, float height, out Image img)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(0f, height);

        img = go.AddComponent<Image>();
        img.color = trackingBarColor;
        img.raycastTarget = false;
        return rect;
    }

    private void BuildRewindBadge(Transform parent)
    {
        var box = new GameObject("RewindBadge", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        var boxRect = (RectTransform)box.transform;
        boxRect.SetParent(parent, false);
        boxRect.anchorMin = new Vector2(0.5f, 1f);
        boxRect.anchorMax = new Vector2(0.5f, 1f);
        boxRect.pivot = new Vector2(0.5f, 1f);
        boxRect.anchoredPosition = new Vector2(0f, -24f);

        var bg = box.GetComponent<Image>();
        bg.color = new Color(0.02f, 0.04f, 0.08f, 0.65f);
        bg.raycastTarget = false;

        var layout = box.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 8, 8);
        layout.childAlignment = TextAnchor.MiddleCenter;

        var fitter = box.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(box.transform, false);
        badgeText = textObj.AddComponent<TextMeshProUGUI>();
        if (UiKit.Font != null) badgeText.font = UiKit.Font;
        badgeText.fontSize = 30f;
        badgeText.fontStyle = FontStyles.Bold;
        badgeText.color = new Color(0.92f, 0.96f, 1f, 1f);
        badgeText.alignment = TextAlignmentOptions.Center;
        badgeText.raycastTarget = false;
        badgeText.text = "<< REW  00:00.0";
    }

    private void SetupAudio()
    {
        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.playOnAwake = false;
        loopSource.loop = true;
        loopSource.spatialBlend = 0f;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;

        if (useProceduralAudioFallback)
        {
            if (rewindLoopClip == null) generatedLoopClip = CreateRewindLoopClip();
            if (rewindStartClickClip == null || rewindEndClickClip == null) generatedClickClip = CreateClickClip();
        }
    }

    private void HandleAudioPause(bool paused)
    {
        if (!enableAudio || loopSource == null) return;

        if (paused && loopSource.isPlaying)
        {
            loopSource.Pause();
            audioPausedByTimescale = true;
        }
        else if (!paused && audioPausedByTimescale)
        {
            loopSource.UnPause();
            audioPausedByTimescale = false;
        }
    }

    private void StopLoopAudio()
    {
        audioPausedByTimescale = false;
        if (loopSource != null && loopSource.isPlaying)
        {
            loopSource.Stop();
        }
    }

    private void StopAllAudio()
    {
        StopLoopAudio();
        if (sfxSource != null && sfxSource.isPlaying)
        {
            sfxSource.Stop();
        }
    }

    // Tam periyotlu düşük motor uğultusu + yumuşak bant hışırtısı (döngü geçişinde çıtırtısız)
    private static AudioClip CreateRewindLoopClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.6f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        float twoPi = Mathf.PI * 2f;
        float filteredNoise = 0f;
        uint rngState = 0x13579BDFu;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float reelMod = 0.8f + 0.2f * Mathf.Sin(twoPi * 5f * t);

            float motor =
                0.35f * Mathf.Sin(twoPi * 180f * t) +
                0.22f * Mathf.Sin(twoPi * 360f * t) +
                0.12f * Mathf.Sin(twoPi * 540f * t);

            // Basit tek kutuplu alçak geçiren filtreli bant hışırtısı
            rngState = rngState * 1664525u + 1013904223u;
            float white = ((rngState >> 16) & 0xFFFF) / 32768f - 1f;
            filteredNoise = Mathf.Lerp(filteredNoise, white, 0.18f);

            samples[i] = Mathf.Clamp((motor * 0.45f + filteredNoise * 0.28f) * reelMod, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("ProceduralRewindLoop", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // Kısa mekanik kaset tuşu / durdurma tık sesi
    private static AudioClip CreateClickClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.045f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        float twoPi = Mathf.PI * 2f;
        uint rngState = 0x2468ACE1u;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 95f);

            rngState = rngState * 1664525u + 1013904223u;
            float white = ((rngState >> 16) & 0xFFFF) / 32768f - 1f;

            float thump = Mathf.Sin(twoPi * 260f * t) * 0.65f + white * 0.35f;
            samples[i] = Mathf.Clamp(thump * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("ProceduralRewindClick", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
