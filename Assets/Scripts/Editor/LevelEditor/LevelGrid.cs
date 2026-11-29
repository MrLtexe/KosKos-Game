using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Bölüm ızgarası: 1 birim = Unit metre (varsayılan 2). Uzun parçaların genişliği ve tüm parçaların yatay konumu yarım birim adımlarıyla.
// Parçanın SOL KENARI ızgara çizgisine oturur (parça kökleri ortadadır; genişliği olmayan parçalarda merkez oturur).
// Birim ayarı ProjectSettings/KosKosLevelGrid.asset dosyasına yazılır: git ile tüm ekip aynı birimi kullanır.
// Izgara çizgileri ve yapışma sadece Level Editör penceresi açıkken, açık sahne bir bölümken ve "Grid" açıkken çalışır.
[FilePath("ProjectSettings/KosKosLevelGrid.asset", FilePathAttribute.Location.ProjectFolder)]
public class LevelGrid : ScriptableSingleton<LevelGrid>
{
    // 2 m: bir birim ≈ karakter boyu, zıplama ≈ 3 birim, atılma ≈ 2 birim, duvar (1 m) yarım birime oturur
    [SerializeField] private float unit = 2f;

    // Bir birimin metre karşılığı
    public static float Unit => Mathf.Max(MinUnit, instance.unit);
    // En küçük adım: yarım birim
    public static float Step => Unit * 0.5f;

    // Pencere açık ve sahne bir bölümse true (LevelEditorWindow ayarlar)
    public static bool Active { get; set; }

    // Izgara açık mı (çizgiler + yapışma). Kişisel tercih: her kullanıcının kendi bilgisayarında saklanır
    public static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledPrefKey, true);
        set
        {
            EditorPrefs.SetBool(EnabledPrefKey, value);
            lastX.Clear();
            SceneView.RepaintAll();
        }
    }

    private const string EnabledPrefKey = "KosKos.LevelGrid.Enabled";

    private const float MinUnit = 0.5f;
    // Ekranda bu kadardan fazla çizgi olacaksa yarım birim çizgileri çizilmez (uzaklaşınca kalabalık olmasın)
    private const int MaxHalfLines = 200;
    private static readonly Color UnitLineColor = new Color(1f, 0.75f, 0.2f, 0.45f);
    private static readonly Color HalfLineColor = new Color(1f, 0.75f, 0.2f, 0.18f);

    // Seçili parçaların son görülen konumu: sadece kullanıcı taşıyınca yapıştırılsın (eski parçalar seçilince kendiliğinden kaymasın)
    private static readonly Dictionary<Transform, float> lastX = new Dictionary<Transform, float>();
    private static bool subscribed;

    public static void SetUnit(float value)
    {
        instance.unit = Mathf.Max(MinUnit, value);
        instance.Save(true);
        SceneView.RepaintAll();
    }

    // Metreyi en yakın yarım birime yuvarlar (en az yarım birim)
    public static float SnapLength(float meters) => Mathf.Max(Step, Mathf.Round(meters / Step) * Step);

    // Merkez X'i, sol kenar (merkez - genişlik/2) ızgaraya oturacak şekilde yuvarlar. width 0 = merkez oturur
    public static float SnapCenterX(float centerX, float width)
    {
        float left = centerX - width * 0.5f;
        return Mathf.Round(left / Step) * Step + width * 0.5f;
    }

    public static void Enable()
    {
        if (subscribed) return;
        subscribed = true;
        SceneView.duringSceneGui += OnSceneGUI;
        Selection.selectionChanged += ResetTracking;
        Undo.undoRedoPerformed += ResetTracking;
        SceneView.RepaintAll();
    }

    public static void Disable()
    {
        if (!subscribed) return;
        subscribed = false;
        SceneView.duringSceneGui -= OnSceneGUI;
        Selection.selectionChanged -= ResetTracking;
        Undo.undoRedoPerformed -= ResetTracking;
        lastX.Clear();
        SceneView.RepaintAll();
    }

    // Seçim değişince ya da geri al / yinele sonrası konumlar yeniden "görülmüş" sayılır (Ctrl+Z eski konuma dönebilsin)
    private static void ResetTracking() => lastX.Clear();

    private static void OnSceneGUI(SceneView view)
    {
        if (!Active || !Enabled || EditorApplication.isPlaying) return;
        SnapMovedPieces();
        if (Event.current.type == EventType.Repaint) DrawLines(view);
    }

    // Taşınan seçili parçaları ızgaraya yapıştırır. Move aracı konumu sürüklemenin başından hesapladığı için sürüklerken de akıcı çalışır
    private static void SnapMovedPieces()
    {
        foreach (Transform selected in Selection.transforms)
        {
            if (!LevelPieceInspector.TryGetPieceRoot(selected.gameObject, out GameObject root, out string piece)) continue;
            Transform t = root.transform;
            float x = t.position.x;

            bool moved = lastX.TryGetValue(t, out float previous) && !Mathf.Approximately(previous, x);
            if (moved)
            {
                float snapped = SnapCenterX(x, LevelPieceInspector.HorizontalWidth(t, piece));
                if (!Mathf.Approximately(snapped, x))
                {
                    // Geri al kaydı yok: taşımanın kendi kaydı Ctrl+Z ile taşımadan önceki konuma döner
                    t.position = new Vector3(snapped, t.position.y, t.position.z);
                    EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
                    x = snapped;
                }
            }
            lastX[t] = x;
        }
    }

    // Görünen alana dikey ızgara çizgileri (z = 0 düzlemi): tam birimler belirgin, yarım birimler soluk
    private static void DrawLines(SceneView view)
    {
        if (!VisibleRange(view.camera, out float minX, out float maxX, out float minY, out float maxY)) return;

        float step = Step;
        bool drawHalf = (maxX - minX) / step <= MaxHalfLines;
        if (!drawHalf && (maxX - minX) / Unit > MaxHalfLines) return;

        float lineStep = drawHalf ? step : Unit;
        int first = Mathf.FloorToInt(minX / lineStep);
        int last = Mathf.CeilToInt(maxX / lineStep);
        for (int i = first; i <= last; i++)
        {
            float x = i * lineStep;
            // Yarım birim adımında çift sıradakiler tam birimdir
            bool isUnit = !drawHalf || i % 2 == 0;
            Handles.color = isUnit ? UnitLineColor : HalfLineColor;
            Handles.DrawLine(new Vector3(x, minY, 0f), new Vector3(x, maxY, 0f));
        }
    }

    // Kameranın z = 0 düzleminde gördüğü dikdörtgen
    private static bool VisibleRange(Camera cam, out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = minY = float.MaxValue;
        maxX = maxY = float.MinValue;
        var plane = new Plane(Vector3.forward, Vector3.zero);
        Vector2[] corners = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        foreach (Vector2 c in corners)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(c.x, c.y, 0f));
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 p = ray.GetPoint(distance);
            minX = Mathf.Min(minX, p.x);
            maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y);
            maxY = Mathf.Max(maxY, p.y);
        }
        return true;
    }
}
