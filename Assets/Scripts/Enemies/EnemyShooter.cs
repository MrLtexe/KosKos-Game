using UnityEngine;

// Düşmanın atış döngüsü: Bekle → Nişan (uyarı çizgisi) → Ateş → Soğuma → Bekle.
// Nişan, oyuncu düz koşmaya devam ederse olacağı yere alınır (zıplamayı yok sayar; çizgi sakin kayar, oyuncu tepki vermezse vurulur).
// Oyuncuyu sahne başında kendisi bulur; sahneye bırakmak yeterli.
[RequireComponent(typeof(EnemyBody))]
public class EnemyShooter : MonoBehaviour
{
    [Header("Nişan")]
    [Tooltip("Nişan noktasının yeni hedefe kayma yumuşaklığı (sn). Büyük = daha sakin çizgi.")]
    [SerializeField] private float aimSmoothTime = 0.08f;

    [Header("Menzil")]
    [Tooltip("Oyuncu bu mesafeye girince nişan almaya başlar (birim).")]
    [SerializeField] private float range = 18f;

    [Tooltip("Oyuncu düşmanı bu kadar geçtikten sonra ateş kesilir (birim). Arkadan vurulmayı engeller. Negatif = düşmana varmadan, önündeki bu mesafede susar (tavan silahının altındaki sessiz alan).")]
    [SerializeField] private float passTolerance = 0.3f;

    [Tooltip("Açıksa oyuncu düşmanı geçtiği anda süren nişan da iptal edilir (tavan silahı: arkadan atış yok). Kapalıysa başlayan nişan her zaman ateşle biter.")]
    [SerializeField] private bool cancelWhenPassed;
    [Header("Zamanlama")]
    [Tooltip("Nişan alma (uyarı çizgisi) süresi (sn).")]
    [SerializeField] private float windUpTime = 0.6f;

    [Tooltip("Ateşten bu kadar önce nişan kilitlenir ve çizgi renk değiştirir (sn).")]
    [SerializeField] private float aimLockTime = 0.15f;

    [Tooltip("Ateşten sonra tekrar nişan almadan önceki bekleme (sn).")]
    [SerializeField] private float cooldownTime = 1.5f;

    [Header("Atış")]
    [Tooltip("Bir atışta çıkan mermi sayısı. 1 = tek mermi, 3 = yelpaze.")]
    [SerializeField] private int bulletsPerShot = 1;

    [Tooltip("Yelpazenin nişan çizgisine göre açısı (derece). Mermiler -açı ile +açı arasına eşit dağılır.")]
    [SerializeField] private float spreadAngle = 0f;

    [Tooltip("Merminin hızı (birim/sn).")]
    [SerializeField] private float bulletSpeed = 14f;

    [Tooltip("Atılacak mermi prefab'ı (sarı = savuşturulabilir, mor = savuşturulamaz).")]
    [SerializeField] private Bullet bulletPrefab;

    [Tooltip("Havuzda önceden hazırlanan mermi sayısı.")]
    [SerializeField] private int prewarmCount = 4;

    [Header("Bağlantılar")]
    [Tooltip("Mermilerin çıktığı nokta.")]
    [SerializeField] private Transform muzzle;

    [Tooltip("Nişan uyarı çizgisi.")]
    [SerializeField] private AimTelegraph telegraph;

    // Stunned: mermisi savuşturuldu, geri dönen mermi gelene kadar ateş etmez (ölmeden hemen önce atış olmasın)
    private enum State { Idle, WindUp, Cooldown, Stunned }

    private State state = State.Idle;
    private float stateStartTime;
    // Şu anki nişan ForceShot ile mi başladı (o zaman geçilse bile iptal edilmez)
    private bool forcedShot;

    // Oyuncuyu gördü ve atış döngüsünde (nişan veya soğuma); devriye dronları bu sürede yerinde durur
    public bool IsEngaged => state != State.Idle;
    public AimTelegraph Telegraph => telegraph;
    private Vector3 aimDirection = Vector3.left;

    // Yumuşatılmış nişan noktası ve oyuncunun en son yerde koştuğu yükseklik
    private Vector3 aimPoint;
    private Vector3 aimPointVelocity;
    private float lastGroundY;

    private EnemyBody body;
    private BulletPool pool;
    private PlayerMotor player;
    private PlayerDeath playerDeath;

    private void Awake()
    {
        body = GetComponent<EnemyBody>();
        // Mermiler düşmanın altında değil, sahne kökünde durur (düşmanın görselleriyle karışmasın)
        var container = new GameObject($"{name}_Bullets").transform;
        pool = new BulletPool(bulletPrefab, container, prewarmCount);
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerMotor>();
        if (player == null)
        {
            Debug.LogError($"[KosKos] {name}: sahnede oyuncu (PlayerMotor) bulunamadı, düşman çalışmayacak.");
            enabled = false;
            return;
        }
        playerDeath = player.GetComponent<PlayerDeath>();
        playerDeath.Respawned += OnPlayerRespawned;
        lastGroundY = player.Position.y;
    }

    private void OnDestroy()
    {
        if (playerDeath != null) playerDeath.Respawned -= OnPlayerRespawned;
    }

    private void OnEnable()
    {
        body.Killed += ResetCycle;
    }

    private void OnDisable()
    {
        body.Killed -= ResetCycle;
    }

    private void Update()
    {
        if (body.IsDead || playerDeath.IsDead) return;

        // Koşu yolu nişanı için: zıplarken değil, yerdeyken koşulan yükseklik
        if (player.IsGrounded) lastGroundY = player.Position.y;

        float elapsed = Time.time - stateStartTime;
        switch (state)
        {
            case State.Idle:
                // cancelWhenPassed: oyuncu atıştan önce geçecekse nişana hiç başlanmaz (yarım kalıp kaybolan çizgi olmasın)
                if (PlayerInRange() && !(cancelWhenPassed && WillPassBeforeFire()))
                {
                    Enter(State.WindUp);
                    forcedShot = false;
                    // Çizgi eski bir noktadan kaymaya başlamasın: ilk karede hedefe otur
                    aimPoint = RunPathTarget(windUpTime);
                    aimPointVelocity = Vector3.zero;
                }
                break;

            case State.WindUp:
                // Nişan başladıysa atış yapılır (oyuncu menzilden çıksa bile): uyarı çizgisi boşa çıkmaz.
                // İstisna: cancelWhenPassed açıksa oyuncu düşmanı geçince nişan iptal (arkadan vurulmaz)
                if (cancelWhenPassed && !forcedShot && PlayerPassed())
                {
                    ResetCycle();
                }
                else if (elapsed < windUpTime - aimLockTime)
                {
                    // Nişan serbest: her karede yeniden hesaplanır
                    float timeUntilFire = windUpTime - elapsed;
                    aimPoint = Vector3.SmoothDamp(aimPoint, RunPathTarget(timeUntilFire), ref aimPointVelocity, aimSmoothTime);
                    aimDirection = (aimPoint - muzzle.position).normalized;
                    telegraph.Show(muzzle.position, aimDirection, false);
                }
                else if (elapsed < windUpTime)
                {
                    // Nişan kilitli: oyuncunun tepki verme anı
                    telegraph.Show(muzzle.position, aimDirection, true);
                }
                else
                {
                    Fire();
                    telegraph.Hide();
                    Enter(State.Cooldown);
                }
                break;

            case State.Cooldown:
                if (elapsed >= cooldownTime) Enter(State.Idle);
                break;
        }
    }

    // Oyuncu düz koşmaya devam ederse merminin onunla buluşacağı nokta (yükseklik = son yerde koşulan yükseklik)
    private Vector3 RunPathTarget(float timeUntilFire)
    {
        Vector3 start = player.Position;
        Vector3 target = new Vector3(start.x + player.CurrentSpeed * timeUntilFire, lastGroundY, 0f);
        // Mermi uçuş süresi hedefin uzaklığına bağlı; iki adımda yeterince yakınsar
        for (int i = 0; i < 2; i++)
        {
            float travelTime = Vector3.Distance(muzzle.position, target) / bulletSpeed;
            target.x = start.x + player.CurrentSpeed * (timeUntilFire + travelTime);
        }
        return target;
    }

    // Mermisi kılıçla geri gönderildi: nişan iptal, ölene (ya da oyuncu yeniden doğana) kadar ateş yok
    public void OnBulletReflected()
    {
        telegraph.Hide();
        Enter(State.Stunned);
    }

    // Menzil/geçiş kontrolü olmadan hemen nişan alıp ateş eder (ör. kovalayan devriye dronunun son atışı)
    public void ForceShot()
    {
        if (player == null || body.IsDead || playerDeath.IsDead || state == State.WindUp) return;
        Enter(State.WindUp);
        forcedShot = true;
        aimPoint = RunPathTarget(windUpTime);
        aimPointVelocity = Vector3.zero;
    }

    private bool PlayerInRange()
    {
        // Oyuncu düşmanı geçtiyse ateş yok
        if (PlayerPassed()) return false;
        return (player.transform.position - transform.position).sqrMagnitude <= range * range;
    }

    private bool PlayerPassed() => player.transform.position.x > transform.position.x + passTolerance;

    // Oyuncu şu hızla koşarsa nişan süresi dolmadan susma noktasını geçer mi
    private bool WillPassBeforeFire()
    {
        float distanceLeft = transform.position.x + passTolerance - player.transform.position.x;
        return player.CurrentSpeed * windUpTime >= distanceLeft;
    }

    private void Fire()
    {
        for (int i = 0; i < bulletsPerShot; i++)
        {
            float angle = bulletsPerShot > 1
                ? Mathf.Lerp(-spreadAngle, spreadAngle, i / (float)(bulletsPerShot - 1))
                : 0f;
            Vector3 direction = Quaternion.Euler(0f, 0f, angle) * aimDirection;
            pool.Get().Launch(muzzle.position, direction, bulletSpeed, body, pool);
        }
    }

    private void Enter(State next)
    {
        state = next;
        stateStartTime = Time.time;
    }

    private void ResetCycle()
    {
        Enter(State.Idle);
        telegraph.Hide();
    }

    private void OnPlayerRespawned()
    {
        // Yeniden doğuş tamamlandığında ekranda mermi kalmasın ve nişan baştan başlasın
        ResetCycle();
        pool.ReturnAll();
    }
}
