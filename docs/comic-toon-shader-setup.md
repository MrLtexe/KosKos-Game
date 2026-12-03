# Çizgi Roman Shader — Kurulum Tarifi

İki parça var, birbirinden bağımsız:

1. **ComicToon** — objelerin materyali: iki tonlu keskin gölge, isteğe bağlı halftone noktaları ve parlama.
2. **ComicOutline** — ekranın tamamına uygulanan mürekkep konturu (dış hatlar + iç kenarlar).

Kod parçaları hazır: `Assets/Shaders/ComicToon/ComicToonLighting.hlsl` ve `ComicOutline.hlsl`. Bu tarifte sadece Shader Graph'ları kurup bağlıyorsun.

**Genel ipuçları**
- Düğüm eklemek: graph'ta boş yere sağ tık > **Create Node** (ya da Space), adını yaz.
- Property eklemek: **Blackboard**'da **+** > türü seç. Seçince **Graph Inspector > Node Settings**'te Name, Reference, Default, Tooltip ayarlanır.
- **Reference** alanlarını tam yazıldığı gibi gir (büyük/küçük harf önemli); PlaceholderColor ve materyaller bunlara bağlı.
- Her değişiklikten sonra sol üstten **Save Asset**.

---

## Bölüm 1: ComicToon (materyal)

### 1.1 Graph'ı oluştur
1. Project'te `Assets/Shaders/ComicToon` klasörüne sağ tık > **Create > Shader Graph > URP > Unlit Shader Graph**, adı `ComicToon`.
2. Çift tıkla aç. **Graph Inspector > Graph Settings**:
   - **Precision: Single** (Half olursa Custom Function'lar bulunamaz)
   - Surface Type: **Opaque**
   - **Cast Shadows**: açık
   - **Keep Lighting Variants**: **açık** — objenin gölge alabilmesi için şart. Bu olmazsa gölge **hata vermeden** hiç düşmez.

### 1.2 Property'ler (Blackboard)

| Name | Reference | Tür | Varsayılan | Tooltip |
|---|---|---|---|---|
| Base Color | `_BaseColor` | Color | beyaz | Objenin ana rengi. |
| Shadow Tint | `_ShadowTint` | Color | R 0.45 G 0.38 B 0.42 | Gölge rengi = ana renk × bu renk. Koyu = daha koyu gölge. |
| Shadow Threshold | `_ShadowThreshold` | Float, Mode **Slider** -1..1 | 0.1 | Gölge sınırının yeri. Büyük = daha geniş gölge. |
| Shadow Softness | `_ShadowSoftness` | Float, Slider 0..0.5 | 0.02 | Gölge sınırının yumuşaklığı. 0 = bıçak gibi keskin. |
| Dot Scale | `_DotScale` | Float | 6 | Halftone: metre başına nokta sayısı. Büyük = küçük ve sık noktalar. |
| Dot Angle | `_DotAngle` | Float | 45 | Halftone: nokta ızgarasının açısı (derece). |
| Halftone Strength | `_HalftoneStrength` | Float, Slider 0..1.5 | 0.8 | Halftone: en karanlıkta noktaların büyüklüğü. 1 = noktalar birbirine değer. |
| Halftone Softness | `_HalftoneSoftness` | Float, Slider 0..1 | 0.4 | Halftone: noktaların aydınlıktan gölgeye ne kadar geniş bir alanda büyüdüğü. Büyük = daha yumuşak geçiş. |
| Specular Size | `_SpecularSize` | Float, Slider 0.8..1 | 0.96 | Parlama büyüklüğü. 1'e yakın = daha küçük parlama. |
| Band Count | `_BandCount` | Float | 2 | Gölge bandı sayısı. 2 = iki tonlu (açık/koyu); 3-5 = açıktan koyuya düz ton bantları. Ara bantlar ana renk ile gölge rengi arasındaki tonlardır. Halftone kapalıyken görünür. |

**Base Color**'ı ana renk yap: Blackboard'da Base Color'a sağ tık > **Set as Main Color** (sürüme göre Node Settings'te "Main Color" kutusu da olabilir). Bu olmazsa PlaceholderColor renk veremez.

### 1.3 Keyword'ler (Blackboard > + > Keyword > Boolean)

| Name | Reference | Definition | Scope | Exposed | Default |
|---|---|---|---|---|---|
| Halftone | `_HALFTONE` | Shader Feature | Local | açık | kapalı |
| Specular | `_SPECULAR` | Shader Feature | Local | açık | kapalı |

> Gölge keyword'lerini (`_MAIN_LIGHT_SHADOWS` vb.) **elle ekleme**: 1.1'deki **Keep Lighting Variants** bunları zaten ekliyor; ikisi birlikte olursa keyword'ler çakışır.

**Custom Function'lar için genel kural (1.4–1.9 ve 2.3):** Inputs ve Outputs listesini tarifteki **sırayla** ekle; sıra HLSL'deki fonksiyonla aynı olmalı, yoksa graph derlenmez ya da değerler karışır.

### 1.4 Ana ışık
1. **Position** düğümü, Space: **World**.
2. **Custom Function** düğümü. Graph Inspector'da:
   - Type: **File**, Source: `ComicToonLighting.hlsl`, Name: `MainLightToon`
   - Inputs: `WorldPos` (Vector3)
   - Outputs: `Direction` (Vector3), `Color` (Vector3), `ShadowAtten` (Float)
3. Position → `WorldPos`.

### 1.5 İki tonlu aydınlık
1. **Normal Vector** düğümü, Space: **World**.
2. **Custom Function**: File, `ComicToonLighting.hlsl`, Name: `ToonRamp`
   - Inputs: `Normal` (Vector3), `LightDir` (Vector3), `ShadowAtten` (Float), `Threshold` (Float), `Softness` (Float)
   - Output: `Lit` (Float)
3. Bağla: Normal Vector → Normal, MainLightToon.Direction → LightDir, MainLightToon.ShadowAtten → ShadowAtten, Shadow Threshold → Threshold, Shadow Softness → Softness.
4. Bu düğüme **ToonRamp (Ana)** de (sağ tık > Rename ya da üstüne not).
5. **Çok bantlı gölge (eklendi):** Bu ana düğümün Name'i `ToonBands` yapıldı ve Inputs listesinin sonuna `BandCount` (Float) eklendi; Band Count property'si buna bağlı. BandCount = 2 iken eski `ToonRamp` ile birebir aynı sonucu verir. Halftone için kullanılan ikinci ramp (ToonRamp (Nokta)) değişmedi.

### 1.6 Gölge rengi
1. **Multiply**: Base Color × Shadow Tint → buna **Gölge** diyeceğiz.

### 1.7 Halftone
1. İkinci bir **ToonRamp** Custom Function'ı kopyala (Ctrl+D). Aynı bağlantılar, tek fark: Softness girişine **Halftone Softness**. Buna **ToonRamp (Nokta)** de. (Noktalar böylece gölgede birden değil, aydınlıktan gölgeye doğru yavaş yavaş büyür.)
2. **Custom Function**: File, `ComicToonLighting.hlsl`, Name: `Halftone`
   - Inputs: `WorldPos` (Vector3), `WorldNormal` (Vector3), `Lit` (Float), `DotScale` (Float), `DotAngle` (Float), `Strength` (Float)
   - Output: `Mask` (Float)
3. Bağla: Position(World) → WorldPos, Normal Vector(World) → WorldNormal, ToonRamp (Nokta).Lit → Lit, Dot Scale, Dot Angle, Halftone Strength.

### 1.8 Ton seçimi
1. **Lerp (İki ton)**: A = Gölge, B = Base Color, T = ToonRamp (Ana).Lit
2. **Lerp (Halftone)**: A = Base Color, B = Gölge, T = Halftone.Mask
3. Blackboard'dan **Halftone** keyword'ünü graph'a sürükle (Keyword düğümü olur): **Off** = Lerp (İki ton), **On** = Lerp (Halftone). Çıkışına **Ton** diyeceğiz.

### 1.9 Parlama
1. **View Direction** düğümü, Space: **World**.
2. **Custom Function**: File, `ComicToonLighting.hlsl`, Name: `ToonSpecular`
   - Inputs: `Normal` (Vector3), `LightDir` (Vector3), `ViewDir` (Vector3), `Size` (Float)
   - Output: `Mask` (Float)
3. Bağla: Normal Vector(World), MainLightToon.Direction, View Direction, Specular Size.
4. **Multiply**: ToonSpecular.Mask × ToonRamp (Ana).Lit (gölgede parlama olmasın).
5. **Add**: Ton + (bu çarpım).
6. **Specular** keyword düğümü: **Off** = Ton, **On** = Add çıkışı.

### 1.10 Işık rengi ve çıkış
1. **Multiply**: Specular keyword çıkışı × MainLightToon.Color
2. Sonucu **Fragment > Base Color**'a bağla. **Save Asset**.

### 1.10b Ek ışıklar (Point / Spot) — eklendi
Graph **Unlit** kalmalı (Lit'e çevrilirse Unity kendi ışıklandırmasını üstüne ekler ve toon görünüm bozulur).
1. **Custom Function**: File, `ComicToonLighting.hlsl`, Name: `AdditionalLightsToon`
   - Inputs: `WorldPos` (Vector3), `Normal` (Vector3), `Threshold` (Float), `Softness` (Float), `BandCount` (Float)
   - Outputs: `Color` (Vector3), `Lit` (Float)
   - Bağla: Position(World), Normal Vector(World), Shadow Threshold, Shadow Softness, Band Count.
2. **Maximum**: A = ToonRamp (Nokta).Lit, B = AdditionalLightsToon.Lit → Halftone'un `Lit` girişine (lamba altında noktalar küçülür).
3. **Multiply**: Base Color × AdditionalLightsToon.Color.
4. **Add**: (1.10'daki son Multiply) + (3. adımdaki Multiply) → **Fragment > Base Color**.
Sonuç: ek ışıklar ışığın renginde, bantlı ve keskin sınırlı aydınlık lekeleri çizer. Ek ışık yoksa görünüm değişmez. Ek ışıklarda eşik en az 0.05 kullanılır (Shadow Threshold eksiye çekilse bile ışık ulaşmayan yer boyanmaz).

### 1.11 Test materyali
1. `ComicToon` shader'ına sağ tık > **Create > Material**, adı `M_ComicToon_Test`.
2. Boş bir sahnede bir **Cube**, bir **Sphere**, altlarına büyük bir **Plane** koy, hepsine `M_ComicToon_Test` ver. Sahnede bir **Directional Light** olsun (Shadow Type: Soft ya da Hard Shadows).

### 1.12 (İsteğe bağlı) Ekran uzayı halftone denemesi
Noktaları ekrana sabit görmek istersen (karşılaştırma için; bu modda kamera kayınca noktalar objenin üzerinde kayar):
1. **Screen Position** (Mode: **Raw** değil, **Default**) ve **Screen** düğümü ekle.
2. **Multiply**: Screen Position.xy × (Screen.Width, Screen.Height) → piksel koordinatı. Bunu **Multiply** ile 0.01 ile çarp (Dot Scale yine metre yerine "100 piksel başına nokta" gibi çalışır).
3. **Vector 3** düğümü: X, Y = bu sonuç, Z = 0 → Halftone'un `WorldPos` girişine.
4. Halftone'un `WorldNormal` girişine sabit **Vector 3** (0, 0, 1) bağla (düz XY düzlemi seçilsin).
Geri dönmek için iki girişi tekrar Position(World) ve Normal Vector(World)'e bağla.

### 1.13 Kontrol listesi
1. Graph kaydedilince Console'da hata yok, graph önizlemesi pembe değil.
2. Küpte aydınlık ve gölge tarafı arasında keskin sınır var; **Shadow Softness** artınca sınır yumuşuyor.
3. Küre, Plane'in üzerine **gölge düşürüyor** ve gölge alanı da gölge renginde. (Düşmüyorsa 1.1'deki **Keep Lighting Variants**'ı kontrol et.)
4. Materyalde **Halftone** tikini aç: gölgeli kısımlarda taban renk üzerinde koyu noktalar; ışığa **dik bakan** yüzde nokta yok, ışığa yan bakan yüzlerde küçük noktalar olabilir (Halftone Softness ne kadar büyükse o kadar geniş alanda; 0 yapınca noktalar sadece gölgede kalır).
5. Küpün **üst ve yan yüzlerinde** noktalar yuvarlak (çizgi şeklinde değil).
6. Scene'de kamerayı sağa sola kaydır: noktalar objenin üzerinde **kaymıyor**, objeyle birlikte hareket ediyor.
7. **Specular** tikini aç: kürede küçük, keskin bir parlama; gölgeli tarafta parlama yok.
8. Bir bölümde bir Ground'un materyalini `M_ComicToon_Test` yap, Play'e bas: obje PlaceholderColor'daki rengini alıyor.

---

## Bölüm 2: ComicOutline (ekran konturu)

### 2.1 Graph'ı oluştur
1. `Assets/Shaders/ComicToon` > sağ tık > **Create > Shader Graph > URP > Fullscreen Shader Graph**, adı `ComicOutline`.

### 2.2 Property'ler

| Name | Reference | Tür | Varsayılan | Tooltip |
|---|---|---|---|---|
| Outline Color | `_OutlineColor` | Color | siyah | Kontur rengi. |
| Thickness | `_Thickness` | Float, Slider 1..4 | 2 | Çizgi kalınlığı (piksel). Tam sayı adımlarla değişir (1-2 ince, 3-4 kalın). |
| Depth Sensitivity | `_DepthSensitivity` | Float | 0.15 | Dış hat hassasiyeti: derinlikte bu oranda sıçrama kontur olur. Küçük = daha çok çizgi. |
| Normal Sensitivity | `_NormalSensitivity` | Float | 0.4 | İç kenar hassasiyeti: yüzey yönündeki değişim. Küçük = daha çok iç çizgi. |
| Max Depth | `_MaxDepth` | Float | 80 | Bu mesafeden (metre) uzak yerlere kontur çizilmez: gökyüzü / ufuk çizgisi çıkmasın. |

### 2.3 Düğümler
1. **Screen Position** düğümü, Mode: **Default**. Çıkışından **Split** ya da **Swizzle** ile `xy`.
2. **Custom Function**: File, `ComicOutline.hlsl`, Name: `EdgeDetect`
   - Inputs: `UV` (Vector2), `Thickness` (Float), `DepthSensitivity` (Float), `NormalSensitivity` (Float), `MaxDepth` (Float)
   - Output: `Edge` (Float)
3. Bağla: Screen Position.xy → UV ve dört property.
4. **URP Sample Buffer** düğümü, Source Buffer: **BlitSource**; UV girişini boş bırak (ya da Screen Position).
5. **Lerp**: A = URP Sample Buffer (RGB), B = Outline Color, T = EdgeDetect.Edge
6. Lerp → **Fragment > Base Color**. **Save Asset**.

### 2.4 Materyaller
1. `ComicOutline` > sağ tık > Create > Material: `M_ComicOutline_PC` (Thickness 2) ve `M_ComicOutline_Mobile` (Thickness 1).

### 2.5 Renderer'lara ekle (iki renderer için de)
1. `Assets/Settings/PC_Renderer` aç. Inspector'da en altta **Add Renderer Feature > Full Screen Pass Renderer Feature**.
   - Pass Material: `M_ComicOutline_PC`
   - Injection Point: **Before Rendering Transparents** (sonrası seçilirse kontur karakter sprite'ının ve parçacıkların **üstüne** çizilir)
   - Requirements: **Depth** ve **Normal** (ikisi de işaretli)
   - **Fetch Color Buffer**: işaretli kalsın (URP Sample Buffer buna bağlı)
2. `Assets/Settings/Mobile_Renderer` için aynısı, Pass Material: `M_ComicOutline_Mobile`.

### 2.6 Kontrol listesi
1. Game görünümünde tüm objelerin dış hatları siyah; **küp köşelerinde kopukluk yok**.
2. Üst üste binen iki küpün arasında ve bir küpün yüz kenarlarında **iç çizgiler** var.
3. Ufuk / gökyüzü sınırında istenmeyen çizgi yok. Varsa **Max Depth**'i küçült.
4. Karakter sprite'ının etrafında kontur yok (beklenen: sprite derinlik yazmıyor) ve arkasındaki küplerin çizgileri sprite'ın **üstünde görünmüyor**.
5. **Edit > Project Settings > Quality**'de Mobile seviyesine geç: kontur hâlâ var ve **iç kenarlar** da çiziliyor.
6. Thickness değişince çizgi kalınlığı değişiyor; kamera uzaklaşınca çizgiler kalınlaşmıyor ya da çoğalmıyor.
7. Mobile ayarında (mümkünse telefonda) kare hızı belirgin düşmüyor. **Window > Analysis > Profiler**'da Full Screen Pass'ın süresini not et.

### Sorun giderme
- **Graph pembe / Console'da include hatası:** Custom Function'da Source olarak doğru `.hlsl` seçili mi, Name'de `_float` eki **yazılmamış** mı kontrol et.
- **Gölge yok:** Graph Settings'te **Keep Lighting Variants** açık mı, ışığın Shadow Type'ı "No Shadows" değil mi.
- **Kontur hiç yok:** Renderer Feature doğru renderer'da mı (Quality ayarının kullandığı renderer), Requirements'ta Depth ve Normal işaretli mi.
- **Her yerde çizgi (gürültü):** Depth/Normal Sensitivity değerlerini büyüt.
