using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using U = TestSceneBuilderUtils;
using B = SectionBTestSceneBuilder;
using C = SectionCGadgetsTestSceneBuilder;
using DE = SectionDEnemiesTestSceneBuilder;
using DT = SectionDTraversalTestSceneBuilder;

// Bölüm kiti: bölüm editörünün paletindeki her parça için bir prefab üretir (Assets/LevelKit/<Kategori>/<Parça>.prefab).
// KosKos > Level Kit > Build Kit Prefabs. Parçalar test dünyasıyla aynı yardımcılarla kurulur, yani aynı davranır.
// Var olan prefab'lara DOKUNMAZ (sadece eksikleri üretir): üretildikten sonra prefab'lar ekibindir, görseli sanatçılar değiştirir.
// Her parçanın kökü boş bir nesnedir ve kökün konumu parçanın "zemin çizgisi"dir (zemin üst yüzeyi kökte y=0).
public static class LevelKitBuilder
{
    public const string KitRoot = "Assets/LevelKit";

    public const string GroundCategory = "Ground & Walls";
    public const string EnemiesCategory = "Enemies";
    public const string TraversalCategory = "Traversal";
    public const string FlowCategory = "Flow & Pickups";

    // Bölüm editörünün yeni bölümde kullandığı parça adları
    public const string GroundPiece = "Ground";
    public const string SafeZonePiece = "SafeZone";
    public const string GoalPiece = "Goal";
    public const string KillZonePiece = "KillZone";

    private struct Piece
    {
        public string category, name;
        public Action<Transform, U.Layers> build;
    }

    private static Piece[] Pieces => new[]
    {
        P(GroundCategory, GroundPiece, (r, l) => U.Ground(r, l.Ground, "Ground", -5f, 5f)),
        P(GroundCategory, "Wall", (r, l) => U.Block(r, l.Ground, "Wall", -0.5f, 0f, 1f, 4f)),
        P(GroundCategory, "ThinWall", (r, l) =>
            U.Colorize(U.Block(r, l.Phaseable, "ThinWall", -0.25f, 0f, 0.5f, 4f), PrototypeLevelsBuilder.ThinWallColor)),
        P(GroundCategory, "Breakable", (r, l) => B.BreakableBlock(r, l.Ground, "Breakable", -0.5f, 0f, 1f, 2f)),
        P(GroundCategory, "MetalCeiling", (r, l) =>
        {
            GameObject ceiling = U.Block(r, l.Ground, "MetalCeiling", -5f, 5f, 10f, 1f);
            U.Colorize(ceiling, C.SteelColor);
            ceiling.AddComponent<MetalCeiling>();
        }),
        P(GroundCategory, "MetalWall", (r, l) => C.MetalWallBetween(r, "MetalWall", -5f, 5f, 0f, 7f)),
        P(GroundCategory, "Spike", (r, l) => SpikeAt(r)),

        P(EnemiesCategory, "Turret", (r, l) => DE.Turret(r, l, "Turret", 0f, DE.TurretBullet(l))),
        P(EnemiesCategory, "Drone", (r, l) => DE.Drone(r, l, "Drone", 0f, 5f, DE.DroneBullet(l), 10f)),

        P(TraversalCategory, "LaunchPad", (r, l) => DT.LaunchPadAt(r, "LaunchPad", -0.75f)),
        // Düz başlar: uzatmak için kökün X ölçeği, eğim için kökün Z dönüşü değiştirilir
        P(TraversalCategory, "Zipline", (r, l) => DT.ZiplineBetween(r, "Zipline", new Vector3(-5f, 4f, 0f), new Vector3(5f, 4f, 0f))),
        P(TraversalCategory, "SlingZone", (r, l) => DT.SlingZoneAt(r, "SlingZone", new Vector3(0f, 4f, 0f))),
        P(TraversalCategory, "HookPoint", (r, l) => C.HookPointAt(r, "HookPoint", new Vector3(0f, 5f, 0f))),
        P(TraversalCategory, "Battery", (r, l) => C.BatteryAt(r, "Battery", new Vector3(0f, 2f, 0f))),
        P(TraversalCategory, "TravelBubble", (r, l) => DT.BubbleAt(r, "TravelBubble", new Vector3(0f, 1.5f, 0f),
            new[] { new Vector3(6f, 5f, 0f), new Vector3(12f, 3f, 0f) }, new Vector3(1f, 0.5f, 0f), 14f)),

        P(FlowCategory, SafeZonePiece, (r, l) => U.SafeZoneAt(r, "SafeZone", 0f, false)),
        P(FlowCategory, GoalPiece, (r, l) => LevelPieces.Goal(r, 0f)),
        P(FlowCategory, KillZonePiece, (r, l) => U.KillZone(r, 0f, 40f)),
        // Kimlik boş: bölüm editörü parçayı yerleştirirken atar
        P(FlowCategory, "Kumas", (r, l) => LevelPieces.Kumas(r, "", new Vector3(0f, 1.2f, 0f))),
        P(FlowCategory, "Belge", (r, l) => LevelPieces.Belge(r, "", new Vector3(0f, 1.5f, 0f))),
        P(FlowCategory, "SwordUnlock", (r, l) => SwordUnlockAt(r, new Vector3(0f, 1.2f, 0f))),
        P(FlowCategory, "DialogueTrigger", (r, l) => DialogueTriggerAt(r))
    };

    // Bölüm içi diyalog alanı: görünmez tetik kutusu (editörde collider çizgisiyle görünür). Diyalog Inspector'dan atanır
    private static void DialogueTriggerAt(Transform parent)
    {
        var zone = new GameObject("DialogueTrigger");
        zone.transform.SetParent(parent);
        zone.transform.localPosition = new Vector3(0f, 3f, 0f);
        var col = zone.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(2f, 6f, U.LevelDepth);
        zone.AddComponent<DialogueTrigger>();
    }

    // Kılıç açma noktası (geçici görsel: altın renkli dikey çubuk). Bölüm loadout'unda kılıç kapalıyken kullanılır
    private static void SwordUnlockAt(Transform parent, Vector3 position)
    {
        GameObject pickup = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pickup.name = "SwordUnlock";
        pickup.transform.SetParent(parent);
        pickup.transform.localPosition = position;
        pickup.transform.localScale = new Vector3(0.3f, 1.4f, 0.3f);
        pickup.GetComponent<Collider>().isTrigger = true;
        pickup.AddComponent<SwordUnlockTrigger>();
        U.Colorize(pickup, new Color(1f, 0.8f, 0.2f));
    }

    // Diken engeli: 3 kırmızı diş + koyu taban + hafif affedici tetik kutusu (kök zemin çizgisinde, y=0)
    private static void SpikeAt(Transform parent)
    {
        var toothColor = new Color(0.9f, 0.15f, 0.15f);
        float[] offsets = { -0.31f, 0f, 0.31f };
        for (int i = 0; i < offsets.Length; i++)
        {
            GameObject tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tooth.name = $"Tooth_{i + 1}";
            UnityEngine.Object.DestroyImmediate(tooth.GetComponent<Collider>());
            tooth.transform.SetParent(parent, false);
            tooth.transform.localPosition = new Vector3(offsets[i], 0.24f, 0f);
            tooth.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tooth.transform.localScale = new Vector3(0.26f, 0.26f, 0.35f);
            U.Colorize(tooth, toothColor);
        }

        GameObject baseBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseBar.name = "Base";
        UnityEngine.Object.DestroyImmediate(baseBar.GetComponent<Collider>());
        baseBar.transform.SetParent(parent, false);
        baseBar.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        baseBar.transform.localScale = new Vector3(1f, 0.12f, 0.5f);
        U.Colorize(baseBar, new Color(0.25f, 0.25f, 0.28f));

        var hazard = new GameObject("Hazard");
        hazard.transform.SetParent(parent, false);
        var col = hazard.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.2f, 0f);
        col.size = new Vector3(0.85f, 0.4f, U.LevelDepth);
        hazard.AddComponent<Spike>();
    }

    private static Piece P(string category, string name, Action<Transform, U.Layers> build)
    {
        return new Piece { category = category, name = name, build = build };
    }

    public static string PrefabPath(string category, string piece) => $"{KitRoot}/{category}/{piece}.prefab";

    [MenuItem("KosKos/Level Kit/Build Kit Prefabs")]
    public static void BuildKit()
    {
        U.Layers layers = U.EnsureLayers();
        U.EnsureFolder("Assets", "LevelKit");

        Scene preview = EditorSceneManager.NewPreviewScene();
        int created = 0;
        try
        {
            foreach (Piece piece in Pieces)
            {
                string path = PrefabPath(piece.category, piece.name);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;

                U.EnsureFolder(KitRoot, piece.category);
                // Kök geçici sahnede; yardımcıların açık sahnede yarattığı nesneler köke bağlanınca oraya taşınır
                var root = new GameObject(piece.name);
                SceneManager.MoveGameObjectToScene(root, preview);
                piece.build(root.transform, layers);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
                created++;
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[KosKos] Bölüm kiti: {created} yeni parça prefab'ı üretildi ({KitRoot}). Var olanlara dokunulmadı.");
    }
}
