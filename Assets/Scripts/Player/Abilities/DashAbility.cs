using System.Security.Cryptography.X509Certificates;
using UnityEngine;

// Atılma (B.3): karakter kısa süre yerçekimsiz, düz bir çizgide ileri fırlar.
// Havada tek kullanımlık; yere değince veya kılıçla bir şeye vurunca yenilenir.
// Sıyrılganlık (B.3.1) açıksa atılma boyunca Phaseable layer'ındaki nesnelerin içinden geçer.
// Motor'dan önce çalışır: atılmanın bittiği adımda kilit bırakılır ve motor aynı adımda normal koşuya döner
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(PlayerMotor), typeof(PlayerInputReader), typeof(PlayerDeath))]
public class DashAbility : MonoBehaviour
{
    [Tooltip("Atılma sırasındaki yatay hız (birim/sn).")]
    [SerializeField] private float dashSpeed = 22f;

    [Tooltip("Atılmanın süresi (sn). Mesafe = hız x süre.")]
    [SerializeField] private float dashDuration = 0.2f;

    [Tooltip("İki atılma arasındaki bekleme süresi (sn); yerde ve havada geçerli. Havada ayrıca tek atılma hakkı vardır (yere değince / vuruşla yenilenir).")]
    [SerializeField] private float dashCooldown = 0.5f;

    [Tooltip("Erken basılan atılma girdisini gerçek zamanlı saklama süresi (sn).")]
    [SerializeField] private float dashBufferTime = 0.12f;

    [Tooltip("Açıksa kılıç vuruş donması (hit stop) sürerken dash'e basıldığında donma kesilir ve atılma anında başlar.")]
    [SerializeField] private bool cancelHitStopOnDash = true;

    [Header("Sıyrılganlık")]
    [Tooltip("Sıyrılganlık ile içinden geçilebilen layer'lar (Phaseable). Kalın duvarlar bu layer'da OLMAMALI.")]
    [SerializeField] private LayerMask phaseableLayers;

    [Tooltip("Duvarın ya da merminin içinden geçince karakterin yarı saydam kaldığı süre (sn). Geçiş çok kısa sürdüğü için görünsün diye.")]
    [SerializeField] private float phaseVisualHold = 0.15f;

    [Header("Mermiden Kaçış")]
    [Tooltip("Atılma bittikten sonra mermilerden kaçış korumasının (sıyrılganlıkla içinden geçme) devam ettiği ek süre (sn). Toplam koruma = atılma süresi + bu süre (0.2 + 0.2 = 0.4).")]
    [SerializeField] private float dodgeGraceTime = 0.2f;

    [Header("Ses Efekti")]
    [Tooltip("Atılma ses efekti.")]
    [SerializeField] private AudioClip dashSound;

    [Tooltip("Ses efektini çalacak AudioSource (boş bırakılırsa bu objedeki AudioSource kullanılır).")]
    [SerializeField] private AudioSource playerAudioSource;

    public bool IsDashing { get; private set; }
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
    // Bekleme süresi doldu mu (havada ayrıca atılma hakkı da gerekir)
    public bool CooldownReady => Time.time >= lastDashTime + dashCooldown;
    // Sıyrılganlık açık mı? Açıksa atılırken Phaseable layer'ındaki nesnelerin (ince duvarlar) içinden geçer.
    // Bölümün AbilityLoadout'undan PlayerLoadout tarafından ayarlanır
    public bool PhaseUnlocked { get; set; }
    // Mermiden kaçış: atılma sürüyor ya da atılma yeni bitti (tavan silahı mermileri)
    public bool IsDodging => IsDashing || Time.time < dodgeGraceEndTime;
    // Sıyrılganlıklı kaçış: sıyrılganlıklı atılma sürüyor ya da yeni bitti (dron mermileri)
    public bool IsPhaseDodging => isPhasing || (lastDashPhased && Time.time < dodgeGraceEndTime);
    // Şu an bir duvarın ya da düşman mermisinin içinden geçiliyor mu (görsel: karakter yarı saydam)
    public bool IsPhasingThrough => Time.time < phaseVisualUntil;

    private PlayerMotor motor;
    private PlayerInputReader input;
    private PlayerDeath death;
    private SwordAttack sword;

    private bool airDashAvailable = true;
    private bool isPhasing;
    private bool lastDashPhased;
    private float dashEndTime;
    private float dodgeGraceEndTime = float.NegativeInfinity;
    private float lastDashTime = float.NegativeInfinity;
    private float phaseVisualUntil = float.NegativeInfinity;
    private float bufferedUntil = float.NegativeInfinity;
    // Zipline'dan düşünce yere inene kadar atılma yok
    private bool blockedUntilLanded;

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        input = GetComponent<PlayerInputReader>();
        death = GetComponent<PlayerDeath>();
        sword = GetComponent<SwordAttack>();
        if (playerAudioSource == null) playerAudioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        input.DashPressed += OnDashPressed;
        motor.Landed += OnLanded;
        death.Died += OnDied;
        death.Respawned += OnRespawned;
    }

    private void OnDisable()
    {
        input.DashPressed -= OnDashPressed;
        motor.Landed -= OnLanded;
        death.Died -= OnDied;
        death.Respawned -= OnRespawned;
    }

    private void OnDashPressed()
    {
        if (!TryDash())
        {
            bufferedUntil = Time.unscaledTime + dashBufferTime;
        }
    }

    private bool TryDash()
    {
        // Duvar koşusunda atılma yok
        if (IsDashing || death.IsDead || blockedUntilLanded || motor.IsWallRunning) return false;

        bool hitStopping = sword != null && sword.IsHitStopping;
        if (Time.timeScale <= 0f && (!hitStopping || !cancelHitStopOnDash)) return false;

        // Bekleme süresi her atılmaya uygulanır; havada ayrıca atılma hakkı gerekir
        if (Time.time < lastDashTime + dashCooldown) return false;
        bool grounded = motor.IsGrounded;
        if (!grounded && !airDashAvailable) return false;

        if (!motor.TryAcquireControl(this)) return false;

        if (hitStopping && cancelHitStopOnDash)
        {
            sword.CancelHitStop();
        }
        bufferedUntil = float.NegativeInfinity;

        lastDashTime = Time.time;
        if (!grounded) airDashAvailable = false;

        IsDashing = true;
        // Fizik zamanına göre ölçülür; FixedUpdate'teki kontrol ile aynı saat kullanılsın diye
        dashEndTime = Time.fixedTime + dashDuration;
        // Atılma pozu çizimde zaten öne eğik: karakter düz durur (kancadan kalan eğim de sıfırlanır, kanca atılmada eğimi bırakır)
        motor.SetTiltZ(0f);

        isPhasing = PhaseUnlocked;
        if (isPhasing) motor.SetExcludedLayers(phaseableLayers);

        // Atılma ses efekti
        if (dashSound != null && playerAudioSource != null)
        {
            playerAudioSource.PlayOneShot(dashSound);
        }

        motor.SetVelocity(new Vector3(dashSpeed, 0f, 0f));
        return true;
    }

    private void FixedUpdate()
    {
        if (!IsDashing)
        {
            if (Time.unscaledTime <= bufferedUntil) TryDash();
            return;
        }

        bool insideWall = isPhasing && motor.OverlapsAny(phaseableLayers);
        if (insideWall) MarkPhasedThrough();

        // Süre bittiğinde hâlâ bir duvarın içindeysek çıkana kadar atılmaya devam (sıkışmayı önler)
        if (Time.fixedTime >= dashEndTime && !insideWall)
        {
            EndDash();
            return;
        }

        // Atılma boyunca hız sabit, yerçekimi yok
        motor.SetVelocity(new Vector3(dashSpeed, 0f, 0f));
    }

    private void EndDash()
    {
        IsDashing = false;
        // Mermi koruması atılmadan sonra kısa bir süre daha devam eder
        dodgeGraceEndTime = Time.time + dodgeGraceTime;
        lastDashPhased = isPhasing;
        if (isPhasing)
        {
            motor.SetExcludedLayers(0);
            isPhasing = false;
        }
        motor.ReleaseControl(this);
        if (Time.unscaledTime <= bufferedUntil) TryDash();
    }

    // Duvarın ya da düşman mermisinin içinden geçildi: karakter kısa süre yarı saydam görünür (mermiler de çağırır)
    public void MarkPhasedThrough()
    {
        phaseVisualUntil = Time.time + phaseVisualHold;
    }

    // Kılıç havada bir şeye vurduğunda da çağrılır
    public void RefreshAirDash(bool resetCooldown = false)
    {
        airDashAvailable = true;
        if (resetCooldown) lastDashTime = float.NegativeInfinity;
        if (Time.unscaledTime <= bufferedUntil) TryDash();
    }

    // Zipline'dan düşüş: yere inene kadar atılma kapalı (kılıç isabeti de açmaz)
    public void BlockUntilLanded()
    {
        blockedUntilLanded = true;
    }

    private void OnLanded()
    {
        RefreshAirDash();
        blockedUntilLanded = false;
    }

    private void OnDied()
    {
        // Atılma sırasında ölürsek kilit takılı kalmasın
        if (IsDashing) EndDash();
        // Ölümde ek koruma süresi ve saydamlık taşınmaz
        dodgeGraceEndTime = float.NegativeInfinity;
        phaseVisualUntil = float.NegativeInfinity;
        bufferedUntil = float.NegativeInfinity;
    }

    private void OnRespawned()
    {
        airDashAvailable = true;
        lastDashTime = float.NegativeInfinity;
        dodgeGraceEndTime = float.NegativeInfinity;
        bufferedUntil = float.NegativeInfinity;
        blockedUntilLanded = false;
    }
}
