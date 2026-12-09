using UnityEngine;

// 2B karakterin hangi karede göründüğünü oyunun gerçek durumuna göre seçer (oyuncunun "Visual" çocuğunda durur).
// Yerde / duvarda / tavanda: Animator koşu döngüsünü oynatır.
// Havada: Animator durdurulur, kareler buradan seçilir (zıplamanın gerçek yüksekliğine göre, kısa zıplamada da uzunda da doğru görünür):
//   kalkış (yerden zıplama): koşu 3 → yükseliş: zıplama 1 (bir kare) → 2 (tepeye kadar) → tepe: zıplama 2 (düşmeye başlayana kadar)
//   → düşmeye başlayınca kısa süre: 4 → düşüş: 5 (yere değene kadar). Geçiş karesi boşsa tepeden doğrudan 5.
// Havada ikinci zıplamada kalkış karesi olmadan 1'den başlar. Zıplamadan düşerken (kenardan) doğrudan 5 gösterilir.
// Atılma: dash 1, 2, 3 (hızlı geçiş) → 4 (atılma bitene kadar tutulur). Bitince yerdeyse koşu 1'den, havadaysa düşüş karesinden devam.
// Boost şarjı: kareler şarj kademesini gösterir: başta charge 1, 1. kademede 2, 2. kademede 3, 3. kademede koşu 3 (bırakana kadar). Bırakınca boost kazanıldıysa
// kısa süre boost kareleri (DASH 3 → DASH 4), sonra koşu 1'den; adım 1'e ulaşmadan bırakılırsa doğrudan koşu 1.
// Kılıç: tuşa basınca kılıç 1-5 sırayla bir kez oynar; diğer tüm karelerin üstüne yazar (koşu, zıplama, atılma, şarj).
// Altındaki durum (koşu döngüsü, havadaki aşama) arkada sürer; kılıç bitince oradan devam edilir.
// Kareler setup aracıyla atanır: KosKos > Animation > Setup Player Run Animation.
[RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
public class PlayerSpriteAnimator : MonoBehaviour
{
    [Header("Kareler")]
    [Tooltip("Yerden zıplarken ilk gösterilen geçiş karesi (koşu 3).")]
    [SerializeField] private Sprite takeoffFrame;

    [Tooltip("Yükseliş kareleri, sırayla (zıplama 1, 2). Her biri bir kare süresi gösterilir, sonuncusu tepeye kadar tutulur.")]
    [SerializeField] private Sprite[] riseFrames;

    [Tooltip("Tepe karesi (zıplama 2): tepeye varınca düşmeye başlayana kadar tutulur.")]
    [SerializeField] private Sprite peakFrame;

    [Tooltip("Tepeden düşüşe geçiş karesi (zıplama 4). Boş bırakılırsa tepeden doğrudan düşüş karesine geçilir.")]
    [SerializeField] private Sprite peakToFallFrame;

    [Tooltip("Düşüş karesi (zıplama 5): yere değene kadar kalır.")]
    [SerializeField] private Sprite fallFrame;

    [Tooltip("Atılmaya geçiş kareleri, sırayla (dash 1, 2, 3). Her biri bir geçiş karesi süresi gösterilir.")]
    [SerializeField] private Sprite[] dashTransitionFrames;

    [Tooltip("Atılma karesi (dash 4): geçiş kareleri bitince atılma bitene kadar tutulur.")]
    [SerializeField] private Sprite dashHoldFrame;

    [Tooltip("Şarj kademe kareleri, sırayla (charge 1, 2, 3): şarj başında 1, 1. kademede 2, 2. kademede 3.")]
    [SerializeField] private Sprite[] chargeTransitionFrames;

    [Tooltip("Tam şarj karesi (koşu 3): son kademede şarj bırakılana kadar tutulur.")]
    [SerializeField] private Sprite chargeHoldFrame;

    [Tooltip("Şarj bırakılıp boost kazanılınca gösterilen geçiş kareleri, sırayla (DASH 3).")]
    [SerializeField] private Sprite[] boostTransitionFrames;

    [Tooltip("Boost karesi (DASH 4): geçiş kareleri bitince boost pozu süresi dolana kadar tutulur.")]
    [SerializeField] private Sprite boostHoldFrame;

    [Tooltip("Kılıç kareleri, sırayla (kılıç 1-5). Kılıç tuşuna basınca bir kez oynar.")]
    [SerializeField] private Sprite[] swordFrames;

    [Header("Zamanlama")]
    [Tooltip("Atılma geçiş karelerinin her birinin süresi (sn). 1/36 = koşu karesinden 3 kat hızlı; atılma 0.2 sn sürdüğü için kısa tutulmalı.")]
    [SerializeField] private float dashTransitionFrameTime = 1f / 36f;

    [Tooltip("Atılma bittikten sonra atılma karesinin (dash 4) ekranda kalmaya devam ettiği süre (sn). Sadece görsel; atılmanın hızı ve mesafesi değişmez.")]
    [SerializeField] private float dashHoldAfterTime = 0.1f;

    [Tooltip("Boost geçiş karelerinin (DASH 3) her birinin süresi (sn). 1/36 = koşu karesinden 3 kat hızlı.")]
    [SerializeField] private float boostTransitionFrameTime = 1f / 36f;

    [Tooltip("Şarj bırakılınca boost pozunun (DASH 3 + DASH 4) toplam ekranda kaldığı süre (sn). Sadece görsel; boost hızı değişmez.")]
    [SerializeField] private float boostPoseTime = 0.3f;

    [Tooltip("Kılıç karelerinin her birinin süresi (sn). 0.05 x 5 kare = 0.25 sn = kılıç vuruşunun süresi.")]
    [SerializeField] private float swordFrameTime = 0.05f;

    [Tooltip("Kalkış karesinin (koşu 3) ekranda kaldığı süre (sn). 1/12 = koşu animasyonunun bir karesi.")]
    [SerializeField] private float takeoffTime = 1f / 12f;

    [Tooltip("Yükseliş karelerinin her birinin süresi (sn).")]
    [SerializeField] private float riseFrameTime = 1f / 12f;

    [Tooltip("Dikey hız bu değerin altına inince tepe karesi gösterilir (birim/sn). Büyük = tepe karesi daha uzun görünür.")]
    [SerializeField] private float peakSpeed = 2.5f;

    [Tooltip("Tepeden sonra geçiş karesinin (4) ekranda kaldığı süre (sn).")]
    [SerializeField] private float peakToFallTime = 1f / 12f;

    [Tooltip("Koşu durumunun Animator'daki adı.")]
    [SerializeField] private string runStateName = "Run";

    [Header("Koşu Hızı")]
    [Tooltip("Koşu animasyonu oyuncunun hızına göre hızlanıp yavaşlasın mı? Normal koşu hızında 1x oynar (ör. iki kat hızda 2x).")]
    [SerializeField] private bool matchRunSpeed = true;

    [Tooltip("Koşu animasyonunun en yavaş oynama hızı (çarpan). Çok yavaş koşarken bacaklar donmuş gibi görünmesin.")]
    [SerializeField] private float minRunAnimSpeed = 0.5f;

    [Tooltip("Koşu animasyonunun en hızlı oynama hızı (çarpan). Boost'ta bacaklar bulanıklaşmasın.")]
    [SerializeField] private float maxRunAnimSpeed = 2.5f;

    private enum AirPhase { Takeoff, Rise, Peak, PeakToFall, Fall }

    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private PlayerMotor motor;
    private JumpAbility jump;
    private DashAbility dash;
    private BoostChargeAbility boost;
    private PlayerDeath death;
    private SwordAttack sword;

    // Zıplanan karede motor hâlâ "yerde" diyebilir; bu süre boyunca yere değme sayılmaz (kalkış karesi iptal olmasın)
    private const float JumpGroundGrace = 0.1f;

    private bool inAir;
    private AirPhase phase;
    private float phaseStartTime;
    private float ignoreGroundUntil;
    private bool dashing;
    private float dashStartTime;
    // Atılmanın (fiziğin) bittiği an; atılma sürerken sonsuz
    private float dashReleasedTime;
    private bool charging;
    // Şarjda ulaşılan en yüksek adım (0 = boost yok); bırakınca boost pozu gösterilsin mi buna bakılır
    private int chargeReachedStep;
    private bool boostPosing;
    private float boostPoseStartTime;
    private bool wasAttacking;
    // Kılıç karelerinin başladığı an; kılıç oynamıyorken eksi sonsuz
    private float swordStartTime = float.NegativeInfinity;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        motor = GetComponentInParent<PlayerMotor>();
        jump = GetComponentInParent<JumpAbility>();
        dash = GetComponentInParent<DashAbility>();
        boost = GetComponentInParent<BoostChargeAbility>();
        death = GetComponentInParent<PlayerDeath>();
        sword = GetComponentInParent<SwordAttack>();
    }

    private void OnEnable()
    {
        if (jump != null) jump.Jumped += OnJumped;
        if (boost != null) boost.ChargeStepChanged += OnChargeStepChanged;
    }

    private void OnDisable()
    {
        if (jump != null) jump.Jumped -= OnJumped;
        if (boost != null) boost.ChargeStepChanged -= OnChargeStepChanged;
    }

    // Adım olayı bırakma anından önce gelebilir; LateUpdate'i beklemeden en yüksek adım burada tutulur
    private void OnChargeStepChanged(int step)
    {
        if (step > chargeReachedStep) chargeReachedStep = step;
    }

    private void LateUpdate()
    {
        if (motor == null) return;

        UpdateFrame();
        // Kılıç en üstte: altındaki durum kendi karesini seçti, kılıç oynuyorsa üstüne yazar
        Sprite swordFrame = CurrentSwordFrame();
        if (swordFrame != null) spriteRenderer.sprite = swordFrame;
    }

    // Yeni vuruş başlayınca kılıç kareleri baştan oynar; ölünce hemen kesilir
    private Sprite CurrentSwordFrame()
    {
        if (sword == null || swordFrames == null || swordFrames.Length == 0) return null;

        bool attacking = sword.IsAttacking;
        if (attacking && !wasAttacking) swordStartTime = Time.time;
        wasAttacking = attacking;
        if (death != null && death.IsDead) swordStartTime = float.NegativeInfinity;

        int index = Mathf.FloorToInt((Time.time - swordStartTime) / swordFrameTime);
        return index >= 0 && index < swordFrames.Length ? swordFrames[index] : null;
    }

    // Koşu, zıplama, atılma ve şarj karelerini seçer (kılıç hariç)
    private void UpdateFrame()
    {

        // Atılma sürerken ve bittikten sonra kısa süre kareleri atılma seçer (yerde de havada da)
        bool dashActive = dash != null && dash.IsDashing && dashHoldFrame != null;
        if (dashActive)
        {
            // Yeni atılma (ya da önceki atılmanın bekleme süresinde yeni atılma): geçiş karelerinden başla
            if (!dashing || dashReleasedTime < float.PositiveInfinity) StartDash();
        }
        else if (dashing && dashReleasedTime == float.PositiveInfinity)
        {
            dashReleasedTime = Time.time;
        }
        if (dashing && Time.time < dashReleasedTime + dashHoldAfterTime)
        {
            spriteRenderer.sprite = CurrentDashFrame();
            return;
        }

        bool onSurface = (motor.IsGrounded || motor.IsWallRunning) && Time.time >= ignoreGroundUntil;
        if (dashing) EndDash(onSurface);
        if (UpdateChargePose(onSurface)) return;
        if (onSurface)
        {
            if (inAir) Land();
            UpdateRunSpeed();
            return;
        }

        // Zıplamadan havaya çıkıldıysa (kenardan düşme) doğrudan düşüş
        if (!inAir) EnterAir(UpSpeed > peakSpeed ? AirPhase.Rise : AirPhase.Fall);
        UpdateAirPhase();
        spriteRenderer.sprite = CurrentAirFrame();
    }

    // Zıplama olayı LateUpdate'ten önce gelir: kalkış karesiyle (yerden) ya da 1. kareyle (havada) başlat
    private void OnJumped(bool airJump)
    {
        ignoreGroundUntil = Time.time + JumpGroundGrace;
        // Atılma bitti ama kare hâlâ tutuluyorsa zıplama kareleri hemen başlasın
        if (dashing && !dash.IsDashing) dashing = false;
        boostPosing = false;
        EnterAir(airJump ? AirPhase.Rise : AirPhase.Takeoff);
    }

    private void EnterAir(AirPhase startPhase)
    {
        inAir = true;
        // Havadayken kareleri bu bileşen seçer; Animator koşu karesini üstüne yazmasın
        animator.enabled = false;
        SetPhase(startPhase);
    }

    private void Land()
    {
        inAir = false;
        animator.enabled = true;
        animator.Play(runStateName, 0, 0f);
    }

    // Geri sarma sırasında poz seçimini durdurur; sarma bitince normal animasyona sıfırdan döner
    public void SetRewindPlayback(bool active)
    {
        if (active)
        {
            enabled = false;
            animator.enabled = false;
        }
        else
        {
            ResetVisualState();
            enabled = true;
        }
    }

    public void ResetVisualState()
    {
        inAir = false;
        dashing = false;
        charging = false;
        boostPosing = false;
        chargeReachedStep = 0;
        dashReleasedTime = float.PositiveInfinity;
        ignoreGroundUntil = float.NegativeInfinity;
        if (animator != null)
        {
            animator.enabled = true;
            animator.Play(runStateName, 0, 0f);
        }
    }

    private void StartDash()
    {
        dashing = true;
        dashStartTime = Time.time;
        dashReleasedTime = float.PositiveInfinity;
        // Boost pozu sürerken atılınca poz biter, atılma bitince boost pozuna geri dönülmez
        boostPosing = false;
        // Atılmada kareleri bu bileşen seçer; Animator koşu karesini üstüne yazmasın
        animator.enabled = false;
    }

    // Atılma bitti: yerdeyse koşu her zaman 1. kareden başlar, havadaysa doğrudan düşüş karesi
    private void EndDash(bool onSurface)
    {
        dashing = false;
        ResumeAfterPose(onSurface);
    }

    // Şarj ve boost pozu. Kareyi bu bileşen seçtiyse true döner (koşu / hava kareleri o kare için atlanır)
    private bool UpdateChargePose(bool onSurface)
    {
        if (boost != null && boost.IsCharging && chargeHoldFrame != null)
        {
            if (!charging)
            {
                charging = true;
                chargeReachedStep = boost.CurrentStep;
                boostPosing = false;
                // Şarjda kareleri bu bileşen seçer; Animator koşu karesini üstüne yazmasın
                animator.enabled = false;
            }
            // Kare = ulaşılan kademe (0 = şarj yeni başladı); kareler bitince son kare tutulur
            int step = boost.CurrentStep;
            int count = chargeTransitionFrames != null ? chargeTransitionFrames.Length : 0;
            spriteRenderer.sprite = step < count ? chargeTransitionFrames[step] : chargeHoldFrame;
            return true;
        }

        if (charging)
        {
            charging = false;
            // Adım 1'e ulaşıldıysa ve patlamadıysa boost kazanıldı: boost pozu; yoksa koşuya dön
            bool boosted = chargeReachedStep > 0 && (death == null || !death.IsDead) && boostHoldFrame != null;
            if (boosted)
            {
                boostPosing = true;
                boostPoseStartTime = Time.time;
            }
            else
            {
                ResumeAfterPose(onSurface);
            }
        }

        if (boostPosing)
        {
            float elapsed = Time.time - boostPoseStartTime;
            if (elapsed < boostPoseTime)
            {
                spriteRenderer.sprite = PoseFrame(boostTransitionFrames, boostHoldFrame, elapsed, boostTransitionFrameTime);
                return true;
            }
            boostPosing = false;
            ResumeAfterPose(onSurface);
        }
        return false;
    }

    // Geçiş kareleri sırayla birer süre, sonra tutulan kare
    private static Sprite PoseFrame(Sprite[] transitionFrames, Sprite holdFrame, float elapsed, float frameTime)
    {
        int count = transitionFrames != null ? transitionFrames.Length : 0;
        int index = Mathf.FloorToInt(elapsed / frameTime);
        return index < count ? transitionFrames[index] : holdFrame;
    }

    // Poz (atılma, şarj, boost) bitti: yerdeyse koşu her zaman 1. kareden başlar, havadaysa doğrudan düşüş karesi
    private void ResumeAfterPose(bool onSurface)
    {
        if (onSurface)
        {
            // Land() koşuyu 0. andan (koşu 1) başlatır ve Animator'u açar
            inAir = true;
        }
        else
        {
            EnterAir(AirPhase.Fall);
        }
    }

    private Sprite CurrentDashFrame() =>
        PoseFrame(dashTransitionFrames, dashHoldFrame, Time.time - dashStartTime, dashTransitionFrameTime);

    // Koşu animasyonunun oynama hızı = yatay hız / normal koşu hızı (sınırlarla). Duvar koşusunda dikey hız da sayılır
    private void UpdateRunSpeed()
    {
        if (!matchRunSpeed || motor.RunSpeed <= 0f)
        {
            animator.speed = 1f;
            return;
        }
        Vector3 v = motor.Velocity;
        float speed = motor.IsWallRunning ? ((Vector2)v).magnitude : Mathf.Abs(v.x);
        animator.speed = Mathf.Clamp(speed / motor.RunSpeed, minRunAnimSpeed, maxRunAnimSpeed);
    }

    private void UpdateAirPhase()
    {
        float elapsed = Time.time - phaseStartTime;
        float up = UpSpeed;
        switch (phase)
        {
            case AirPhase.Takeoff:
                if (elapsed >= takeoffTime) SetPhase(AirPhase.Rise);
                break;
            case AirPhase.Rise:
                // Yükseliş kareleri sırayla gösterilir, sonuncusu (zıplama 2) tepeye varana kadar tutulur.
                // Kısa zıplamada kareler bitmeden de tepeye geçilir
                if (up <= peakSpeed) SetPhase(AirPhase.Peak);
                break;
            case AirPhase.Peak:
                // Geçiş karesi yoksa doğrudan düşüş
                if (up < -peakSpeed) SetPhase(peakToFallFrame != null ? AirPhase.PeakToFall : AirPhase.Fall);
                break;
            case AirPhase.PeakToFall:
                if (elapsed >= peakToFallTime) SetPhase(AirPhase.Fall);
                break;
        }
    }

    private Sprite CurrentAirFrame()
    {
        switch (phase)
        {
            case AirPhase.Takeoff:
                return takeoffFrame != null ? takeoffFrame : FirstRiseFrame();
            case AirPhase.Rise:
                if (riseFrames == null || riseFrames.Length == 0) return peakFrame;
                int index = Mathf.Min(Mathf.FloorToInt((Time.time - phaseStartTime) / riseFrameTime), riseFrames.Length - 1);
                return riseFrames[index];
            case AirPhase.Peak:
                return peakFrame;
            case AirPhase.PeakToFall:
                return peakToFallFrame;
            default:
                return fallFrame;
        }
    }

    private Sprite FirstRiseFrame() => riseFrames != null && riseFrames.Length > 0 ? riseFrames[0] : peakFrame;

    private void SetPhase(AirPhase next)
    {
        phase = next;
        phaseStartTime = Time.time;
    }

    // Tavandayken "yukarı" ters döner
    private float UpSpeed => motor.Velocity.y * (motor.IsCeilingMode ? -1f : 1f);
}
