using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Bölüm editörü: seçili kit parçasının sade ayarları (uzunluk, eğim, genişlik, taret/dron değerleri...).
// Boyutlar parçanın DIŞ (kök) nesnesinin ölçeğiyle değişir — elle ölçeklemekle aynı, parçanın içi bozulmaz.
// Tüm değişiklikler Ctrl+Z ile geri alınır; kit prefab'larına dokunulmaz (sadece bu sahnedeki parça değişir).
public static class LevelPieceInspector
{
    // Kit parçasının ölçek 1'deki boyutu (LevelKitBuilder'daki ölçülerle aynı). height 0 = yükseklik ayarı yok
    private struct BaseSize
    {
        public float width, height;
        public BaseSize(float w, float h) { width = w; height = h; }
    }

    private static readonly Dictionary<string, BaseSize> Sizes = new Dictionary<string, BaseSize>
    {
        { "Ground", new BaseSize(10f, 1f) },
        { "Wall", new BaseSize(1f, 4f) },
        { "ThinWall", new BaseSize(0.5f, 4f) },
        { "Breakable", new BaseSize(1f, 2f) },
        // Tavan zeminden 5 yukarıda: yükseklik ölçeği onu da yukarı iterdi; tavanın yerini taşıyarak ayarlayın
        { "MetalCeiling", new BaseSize(10f, 0f) },
        { "MetalWall", new BaseSize(10f, 7f) },
        { "Spike", new BaseSize(1f, 0.5f) },
        { "KillZone", new BaseSize(40f, 0f) }
    };

    // Genişliği ızgara birimiyle (yarım birim adımlarla) ayarlanan uzun parçalar. Diğerleri (duvar, kırılabilir) küçük olduğu için metre olarak kalır
    private static readonly HashSet<string> UnitWidthPieces = new HashSet<string> { "Ground", "MetalCeiling", "MetalWall", "KillZone" };

    private const float ZiplineBaseLength = 10f;

    public static void Draw()
    {
        EditorGUILayout.LabelField("Selected piece", EditorStyles.boldLabel);

        GameObject root = SelectedPieceRoot(out string piece);
        if (root == null)
        {
            EditorGUILayout.HelpBox("Select a piece in the scene to edit it.", MessageType.None);
            return;
        }

        EditorGUILayout.LabelField(piece, root.name);
        EditorGUI.indentLevel++;
        if (piece == "Zipline") DrawZipline(root.transform);
        else if (Sizes.TryGetValue(piece, out BaseSize size)) DrawSize(root.transform, size, UnitWidthPieces.Contains(piece));
        else if (piece == "Turret") DrawTurret(root);
        else if (piece == "Drone") DrawDrone(root);
        else if (piece == "SafeZone") DrawSafeZone(root);
        else if (piece == "Kumas" || piece == "Belge") DrawCollectible(root);
        else if (piece == "DialogueTrigger") DrawDialogueTrigger(root);
        else EditorGUILayout.LabelField("Position only — move it with the Move tool (W).");
        EditorGUI.indentLevel--;
    }

    // Seçili nesnenin (ya da üstündeki) kit parçası kökü ve parçanın adı (kit prefab'ının dosya adı). Kit parçası değilse null
    private static GameObject SelectedPieceRoot(out string piece)
    {
        piece = null;
        if (Selection.gameObjects.Length != 1) return null;
        return TryGetPieceRoot(Selection.activeGameObject, out GameObject root, out piece) ? root : null;
    }

    // Verilen nesnenin (ya da üstündeki) kit parçası kökü ve parçanın adı. Izgara yapışması da kullanır
    public static bool TryGetPieceRoot(GameObject target, out GameObject root, out string piece)
    {
        piece = null;
        root = PrefabUtility.GetOutermostPrefabInstanceRoot(target);
        if (root == null) return false;
        string path = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root));
        if (string.IsNullOrEmpty(path) || !path.StartsWith(LevelKitBuilder.KitRoot + "/")) return false;

        piece = System.IO.Path.GetFileNameWithoutExtension(path);
        return true;
    }

    // Parçanın yatay genişliği (metre); genişliği olmayan parçalar için 0 (merkezi ızgaraya oturur)
    public static float HorizontalWidth(Transform t, string piece)
    {
        if (piece == "Zipline") return ZiplineBaseLength * Mathf.Abs(t.localScale.x) * Mathf.Abs(Mathf.Cos(t.localEulerAngles.z * Mathf.Deg2Rad));
        return Sizes.TryGetValue(piece, out BaseSize size) ? size.width * Mathf.Abs(t.localScale.x) : 0f;
    }

    private static void DrawZipline(Transform t)
    {
        float length = ZiplineBaseLength * t.localScale.x;
        float slope = Mathf.DeltaAngle(0f, t.localEulerAngles.z);
        float left = t.position.x - HorizontalWidth(t, "Zipline") * 0.5f;

        EditorGUI.BeginChangeCheck();
        float units = UnitsField("Length", "Hattın uzunluğu (ızgara birimi, yarım adımlarla).", length);
        slope = EditorGUILayout.Slider(new GUIContent("Slope (°)", "Eğim. Pozitif = sağa doğru yükselir, negatif = alçalır."), slope, -45f, 45f);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(t, "Edit zipline");
        t.localScale = new Vector3(LevelGrid.SnapLength(units * LevelGrid.Unit) / ZiplineBaseLength, 1f, 1f);
        t.localRotation = Quaternion.Euler(0f, 0f, slope);
        KeepLeftEdge(t, left, HorizontalWidth(t, "Zipline"));
    }

    // unitWidth: genişlik ızgara birimiyle (yarım adımlar) girilir; değilse metre olarak serbest
    private static void DrawSize(Transform t, BaseSize size, bool unitWidth)
    {
        float width = size.width * t.localScale.x;
        float height = size.height * t.localScale.y;
        float left = t.position.x - width * 0.5f;

        EditorGUI.BeginChangeCheck();
        if (unitWidth) width = UnitsField("Width", "Genişlik (ızgara birimi, yarım adımlarla). Sol kenar yerinde kalır.", width) * LevelGrid.Unit;
        else width = EditorGUILayout.FloatField(new GUIContent("Width (m)", "Genişlik (metre). Küçük parça: ızgara birimine bağlı değil."), width);
        if (size.height > 0f) height = EditorGUILayout.FloatField(new GUIContent("Height (m)", "Yükseklik (metre). Alt kenar yerinde kalır."), height);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(t, "Edit piece size");
        if (unitWidth) width = LevelGrid.SnapLength(width);
        float sx = Mathf.Max(0.1f, width) / size.width;
        float sy = size.height > 0f ? Mathf.Max(0.1f, height) / size.height : t.localScale.y;
        t.localScale = new Vector3(sx, sy, t.localScale.z);
        KeepLeftEdge(t, left, size.width * sx);
    }

    // Birim alanı: metreyi birime çevirip gösterir (eski parçalarda en yakın yarım birime yuvarlanmış), yanında metre karşılığı
    private static float UnitsField(string label, string tooltip, float meters)
    {
        float unit = LevelGrid.Unit;
        float shown = Mathf.Round(meters / LevelGrid.Step) * 0.5f;
        EditorGUILayout.BeginHorizontal();
        float units = EditorGUILayout.FloatField(new GUIContent($"{label} (units)", tooltip), shown);
        GUILayout.Label($"= {Mathf.Max(0.5f, Mathf.Round(units * 2f) * 0.5f) * unit:0.##} m", GUILayout.Width(70));
        EditorGUILayout.EndHorizontal();
        return Mathf.Max(0.5f, Mathf.Round(units * 2f) * 0.5f);
    }

    // Genişlik değişince sol kenar yerinde kalır; ızgara açıksa ızgaraya da oturur (kök parçanın ortasında)
    private static void KeepLeftEdge(Transform t, float left, float newWidth)
    {
        float x = left + newWidth * 0.5f;
        if (LevelGrid.Enabled) x = LevelGrid.SnapCenterX(x, newWidth);
        t.position = new Vector3(x, t.position.y, t.position.z);
    }

    private static void DrawTurret(GameObject root)
    {
        var shooter = root.GetComponentInChildren<EnemyShooter>(true);
        if (shooter == null) return;
        var so = new SerializedObject(shooter);
        Field(so, "range", "Range", "Oyuncu bu mesafeye girince ateşe başlar (birim). Büyük = daha çok atış.");
        Field(so, "windUpTime", "Aim time (s)", "Her atıştan önceki nişan süresi (sn).");
        Field(so, "cooldownTime", "Gap between shots (s)", "Atıştan sonra bir sonraki nişana kadar bekleme (sn).");
        Field(so, "bulletSpeed", "Bullet speed", "Merminin hızı (birim/sn).");
        so.ApplyModifiedProperties();
    }

    private static void DrawDrone(GameObject root)
    {
        var shooter = root.GetComponentInChildren<EnemyShooter>(true);
        if (shooter == null) return;

        // Yükseklik: dron nesnesinin parça kökünün üstündeki konumu (kök = zemin çizgisi)
        Transform drone = shooter.transform;
        EditorGUI.BeginChangeCheck();
        float height = EditorGUILayout.FloatField(new GUIContent("Height above ground", "Dronun zeminden yüksekliği (birim). En az 4.5: yerdeki oyuncu altından geçebilsin."),
            drone.localPosition.y);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(drone, "Edit drone height");
            drone.localPosition = new Vector3(drone.localPosition.x, Mathf.Max(4.5f, height), drone.localPosition.z);
        }

        var so = new SerializedObject(shooter);
        Field(so, "range", "Range", "Oyuncu bu mesafeye girince ateşe başlar (birim).");
        so.ApplyModifiedProperties();

        var hover = root.GetComponentInChildren<DroneHover>(true);
        if (hover == null) return;
        var hoverSo = new SerializedObject(hover);
        SerializedProperty patrol = hoverSo.FindProperty("patrolOffset");
        EditorGUI.BeginChangeCheck();
        float distance = EditorGUILayout.FloatField(new GUIContent("Patrol distance", "Devriye mesafesi (birim, sağa doğru). 0 = yerinde durur."), patrol.vector3Value.x);
        if (EditorGUI.EndChangeCheck()) patrol.vector3Value = new Vector3(distance, 0f, 0f);
        hoverSo.ApplyModifiedProperties();
    }

    // Bölüm içi diyalog: oynatılacak DialogueData (bölüm sonu diyaloğu gibi). Ctrl+Z ile geri alınır
    private static void DrawDialogueTrigger(GameObject root)
    {
        var trigger = root.GetComponentInChildren<DialogueTrigger>(true);
        if (trigger == null) return;
        var so = new SerializedObject(trigger);
        so.Update();
        EditorGUILayout.PropertyField(so.FindProperty("dialogueData"),
            new GUIContent("Dialogue", "Oyuncu bu alana girince bir kez oynatılacak diyalog. Boşsa hiçbir şey olmaz (Console'a uyarı yazılır)."));
        so.ApplyModifiedProperties();
    }

    // Başlangıç alanı tek olmalı: biri işaretlenince diğerlerinin işareti kalkar
    private static void DrawSafeZone(GameObject root)
    {
        var zone = root.GetComponentInChildren<SafeZone>(true);
        if (zone == null) return;
        var so = new SerializedObject(zone);
        SerializedProperty isStart = so.FindProperty("isStartZone");

        EditorGUI.BeginChangeCheck();
        bool value = EditorGUILayout.Toggle(new GUIContent("Start zone", "Bölüm buradan başlar. Bölümde tek başlangıç alanı olur."), isStart.boolValue);
        if (!EditorGUI.EndChangeCheck()) return;

        if (value)
        {
            foreach (SafeZone other in Object.FindObjectsByType<SafeZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (other == zone) continue;
                var otherSo = new SerializedObject(other);
                otherSo.FindProperty("isStartZone").boolValue = false;
                otherSo.ApplyModifiedProperties();
            }
        }
        isStart.boolValue = value;
        so.ApplyModifiedProperties();
    }

    private static void DrawCollectible(GameObject root)
    {
        var collectible = root.GetComponentInChildren<Collectible>(true);
        if (collectible == null) return;
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.TextField(new GUIContent("ID", "Kayıt dosyasının kullandığı kalıcı kimlik; otomatik verilir, değiştirilmez."), collectible.Id);
        }
    }

    private static void Field(SerializedObject so, string property, string label, string tooltip)
    {
        SerializedProperty p = so.FindProperty(property);
        if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label, tooltip));
    }
}
