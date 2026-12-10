using UnityEngine;
using UnityEngine.Rendering;

// Charge Boost fırlayışı sırasında karakterin arkasında kademeye göre sayısı artan hayalet izi (afterimage) oluşturur.
// Sabit boyutlu SpriteRenderer havuzu kullanır (sıfır GC). PlayerSpriteAnimator'dan sonra çalışır.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(BoostChargeAbility), typeof(PlayerMotor), typeof(PlayerDeath))]
public class BoostGhostTrail : MonoBehaviour
{
    [Header("Hayalet Zamanlaması")]
    [Tooltip("Hayalet bırakma aralığı (sn).")]
    [SerializeField] private float spawnInterval = 0.045f;

    [Tooltip("Boost başlangıcından kaç saniye sonra hayalet etkisinin azalmaya başlayacağı (sn). Bu süreden sonra boost bitene kadar yavaşça kaybolur.")]
    [SerializeField] private float fadeStartDelay = 0.5f;

    [Tooltip("Şarj kademelerine göre aynı anda görünecek hayalet sayıları (1. kademe, 2. kademe, 3. kademe).")]
    [SerializeField] private int[] stepGhostCounts = { 2, 3, 5 };

    [Tooltip("Önceden ayrılmış minimum hayalet havuz boyutu.")]
    [SerializeField] private int poolSize = 10;

    [Header("Görünüm")]
    [Tooltip("Hayalet rengi.")]
    [SerializeField] private Color ghostColor = Color.white;

    [Tooltip("Hayaletin ilk belirdiğindeki saydamlığı (0-1).")]
    [Range(0f, 1f)]
    [SerializeField] private float startAlpha = 0.55f;

    [Tooltip("Hayaletlerin karakterin arkasında kalması için Z kaydırması.")]
    [SerializeField] private float zOffset = 0.05f;

    private struct GhostSlot
    {
        public SpriteRenderer renderer;
        public Transform transform;
        public Color baseColor;
        public float initialAlpha;
        public float remaining;
        public float duration;
    }

    private BoostChargeAbility boost;
    private PlayerMotor motor;
    private PlayerDeath death;
    private SpriteRenderer sourceRenderer;

    private Transform container;
    private GhostSlot[] pool;

    private bool boostTrailActive;
    private float spawnTimer;
    private float boostElapsed;
    private bool fadeStarted;
    private float fadeStartSpeed;
    private float activeGhostLifetime = 0.135f;

    private void Awake()
    {
        boost = GetComponent<BoostChargeAbility>();
        motor = GetComponent<PlayerMotor>();
        death = GetComponent<PlayerDeath>();

        PlayerSpriteAnimator spriteAnim = GetComponentInChildren<PlayerSpriteAnimator>(true);
        sourceRenderer = spriteAnim != null
            ? spriteAnim.GetComponent<SpriteRenderer>()
            : GetComponentInChildren<SpriteRenderer>(true);

        CreatePool();
    }

    private void OnEnable()
    {
        boost.BoostLaunched += OnBoostLaunched;
        death.Died += StopAndClear;
        death.Respawned += StopAndClear;
    }

    private void OnDisable()
    {
        boost.BoostLaunched -= OnBoostLaunched;
        death.Died -= StopAndClear;
        death.Respawned -= StopAndClear;
        StopAndClear();
    }

    private void OnDestroy()
    {
        if (container != null) Destroy(container.gameObject);
    }

    private void CreatePool()
    {
        int maxStepCount = 1;
        if (stepGhostCounts != null)
        {
            for (int i = 0; i < stepGhostCounts.Length; i++)
            {
                if (stepGhostCounts[i] > maxStepCount) maxStepCount = stepGhostCounts[i];
            }
        }

        int count = Mathf.Max(1, poolSize, maxStepCount + 2);
        var root = new GameObject("BoostGhosts");
        container = root.transform;
        pool = new GhostSlot[count];

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject($"Ghost_{i}");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.enabled = false;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            sr.receiveShadows = false;

            pool[i] = new GhostSlot
            {
                renderer = sr,
                transform = go.transform
            };
        }
    }

    private void OnBoostLaunched(int step)
    {
        if (sourceRenderer == null) return;
        int count = StepGhostCount(step);
        float interval = Mathf.Max(0.005f, spawnInterval);
        activeGhostLifetime = count * interval;
        boostElapsed = 0f;
        fadeStarted = false;
        fadeStartSpeed = 0f;
        boostTrailActive = count > 0;
        spawnTimer = 0f;
    }

    private int StepGhostCount(int step)
    {
        if (stepGhostCounts == null || stepGhostCounts.Length == 0) return 2;
        return Mathf.Max(0, stepGhostCounts[Mathf.Clamp(step - 1, 0, stepGhostCounts.Length - 1)]);
    }

    private void LateUpdate()
    {
        if (pool == null || container == null) return;

        if (RewindManager.IsWorldFrozen)
        {
            ClearAllGhosts();
            return;
        }

        float dt = Time.deltaTime;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].remaining <= 0f) continue;

            pool[i].remaining -= dt;
            if (pool[i].remaining <= 0f)
            {
                pool[i].remaining = 0f;
                pool[i].renderer.enabled = false;
            }
            else
            {
                Color c = pool[i].baseColor;
                c.a = pool[i].initialAlpha * (pool[i].remaining / pool[i].duration);
                pool[i].renderer.color = c;
            }
        }

        if (!boostTrailActive) return;

        if (!motor.IsBoosted || death.IsDead || boost.IsCharging)
        {
            boostTrailActive = false;
            return;
        }

        boostElapsed += dt;
        float excessSpeed = Mathf.Max(0f, motor.CurrentSpeed - motor.RunSpeed);
        float intensity = 1f;
        if (boostElapsed >= fadeStartDelay)
        {
            if (!fadeStarted)
            {
                fadeStarted = true;
                fadeStartSpeed = Mathf.Max(0.01f, excessSpeed);
            }
            intensity = Mathf.Clamp01(excessSpeed / fadeStartSpeed);
        }

        spawnTimer -= dt;
        if (spawnTimer <= 0f)
        {
            if (intensity > 0.01f) SpawnGhost(intensity);
            spawnTimer = Mathf.Max(0.005f, spawnInterval);
        }
    }

    private void SpawnGhost(float intensity)
    {
        if (sourceRenderer == null || !sourceRenderer.enabled || sourceRenderer.sprite == null) return;

        int chosen = 0;
        float lowestRemaining = float.MaxValue;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].remaining <= 0f)
            {
                chosen = i;
                break;
            }
            if (pool[i].remaining < lowestRemaining)
            {
                lowestRemaining = pool[i].remaining;
                chosen = i;
            }
        }

        Transform src = sourceRenderer.transform;
        GhostSlot slot = pool[chosen];

        slot.transform.SetPositionAndRotation(src.position + new Vector3(0f, 0f, zOffset), src.rotation);
        slot.transform.localScale = src.lossyScale;

        slot.renderer.sprite = sourceRenderer.sprite;
        slot.renderer.flipX = sourceRenderer.flipX;
        slot.renderer.flipY = sourceRenderer.flipY;
        slot.renderer.sharedMaterial = sourceRenderer.sharedMaterial;
        slot.renderer.sortingLayerID = sourceRenderer.sortingLayerID;
        slot.renderer.sortingOrder = sourceRenderer.sortingOrder - 1;

        float ghostAlpha = startAlpha * intensity;
        Color c = ghostColor;
        c.a = ghostAlpha;
        slot.renderer.color = c;
        slot.renderer.enabled = true;

        slot.baseColor = ghostColor;
        slot.initialAlpha = ghostAlpha;
        slot.duration = Mathf.Max(0.02f, activeGhostLifetime * intensity);
        slot.remaining = slot.duration;
        pool[chosen] = slot;
    }

    private void StopAndClear()
    {
        boostTrailActive = false;
        boostElapsed = 0f;
        fadeStarted = false;
        fadeStartSpeed = 0f;
        ClearAllGhosts();
    }

    private void ClearAllGhosts()
    {
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].renderer == null)
            {
                pool[i].remaining = 0f;
                continue;
            }

            if (pool[i].remaining > 0f || pool[i].renderer.enabled)
            {
                pool[i].remaining = 0f;
                pool[i].renderer.enabled = false;
            }
        }
    }
}
