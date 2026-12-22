# Anime & Çizgi Roman Shader — Kurulum ve Kullanım

Projede iki ana parça bulunur:

1. **AnimeToon (`KosKos/AnimeToon`)** — objelerin ana materyal shader'ı (`Assets/Shaders/ComicToon/AnimeToon.shader`): çok katmanlı anime cel-shading (Aydınlık → 1. Ara Gölge → 2. Ana Gölge → 3. Derin Gölge), SSAO tabanlı köşe/oyuk bantları, kademeli düşen gölgeler, keskin Rim Light, isteğe bağlı Specular ve Halftone.
2. **ComicOutline** — ekranın tamamına uygulanan mürekkep konturu (`Assets/Shaders/ComicToon/ComicOutline.shadergraph`, Fullscreen Pass): derinlik ve normal farkından dış hatları ve iç kenarları çizer.

Eski `ComicToon.shadergraph` ve `ComicToonLighting.hlsl` dosyaları referans olarak bırakılmıştır; `Assets/Materials/ColorPallet1..5/` altındaki 26 palet materyali ve `M_ComicToon_Test.mat` artık **`KosKos/AnimeToon`** kullanmaktadır.

---

## Bölüm 1: `KosKos/AnimeToon` (Ana Anime Shader)

### Neden Önceki Shader Sadece 2 Ton Gösteriyordu?
- Eski `ToonBands` sadece `dot(N, L)` değerini `Threshold (0.1) .. 1.0` arasına bölüyordu; gölgede kalan yarım (`-1 .. 0.1`) tek tona eziliyordu.
- `min(ndotl, ShadowAtten)` düşen gölge olduğu anda ara katmanları atlayıp yüzeyi direkt en koyu renge indiriyordu.
- `Unlit` graph olduğu için URP'nin `ScreenSpaceAmbientOcclusion` (SSAO) verisini hiç okumuyordu; düz bina duvarlarında katman oluşturacak bilgi yoktu.

### Yeni Sistem Nasıl Çalışıyor?
`KosKos/AnimeToon`, her piksel için tek bir **aydınlık/karanlık skoru (`0..1`)** üretir:
1. **Half-Lambert sarması (`_LightWrap`):** `ndotl` açısını `-1..+1` yerine `0..1` aralığına yayarak gölge tarafında da katman üretir.
2. **Alt yüzey koyulaştırması (`_OverhangDarkening`):** Aşağı bakan yüzleri (saçak altları, balkonlar, tavanlar) daha koyu banda iter.
3. **Kademeli düşen gölge (`_CastShadowStrength`):** Başka bir objenin gölgesi düştüğünde yüzeyi direkt `0`'a ezmek yerine belirli oranda karartır; gölgenin içinde de katmanlar yaşamaya devam eder.
4. **5-tap yumuşatılmış SSAO + Texture AO (`_AOInfluence`):** URP'nin SSAO haritasını 5 noktadan yumuşatarak okuyup **bantlama fonksiyonunun içine** sokar. Böylece düz bina duvarlarında bile köşeler, saçak altları ve zemin temas noktaları bulanık bir leke yerine **keskin hatlı ekstra koyu gölge bantları** oluşturur.
5. **Anti-aliased keskin bantlama (`fwidth`):** `QuantizeAnimeBands` sonucu `_BandCount` (2–6) adet net katmana böler (`4` seçiliyken `0`, `1/3`, `2/3`, `1` platoları).
6. **4 Duraklı Anime Renk Paleti:**
   - Aydınlık: `_BaseColor` × `_BaseMap`
   - 1. Gölge (Mid): `_MidShadowTint` (varsayılan hafif soğuk/lila)
   - 2. Gölge (Core): `_ShadowTint`
   - 3. Gölge (Deep): `_DeepShadowTint`
   - `_ShadowSaturation`: gölgelerin grileşip çamurlaşmaması için doygunluk artışı.

### Inspector Ayarları Özeti

| Bölüm | Parametre | Reference | Açıklama |
|---|---|---|---|
| **Base Surface** | Base Map / Base Color | `_BaseMap`, `_BaseColor` | Ana doku ve renk (`[MainColor]`, `PlaceholderColor` ile uyumlu). |
| | Alpha Clipping / Cutoff | `_AlphaClip`, `_Cutoff` | Yaprak, tel, saç gibi şeffaf kesimli dokular için (`_ALPHATEST_ON`). |
| | Cull Mode | `_Cull` | Arka yüz kırpma (`Back`, `Front`, `Off`). |
| | Normal Map / Scale | `_UseNormalMap`, `_BumpMap`, `_BumpScale` | Normal map desteği (`_NORMALMAP`). `DepthNormals` pass'inde de kullanılır. |
| | Occlusion Map / Strength | `_OcclusionMap`, `_OcclusionStrength` | İsteğe bağlı baked AO haritası (yeşil kanal). |
| **Anime Shadow Layers** | Shadow Band Count | `_BandCount` | Katman sayısı (2..6, varsayılan **4**). |
| | Shadow Threshold | `_ShadowThreshold` | Bantların genel kayması (`0.1` nötr merkez). |
| | Band Edge Softness | `_ShadowSoftness` | Bant sınırlarının yumuşaklığı (`0` = jilet gibi keskin, `fwidth` AA ile tırtıksız). |
| | Half-Lambert Wrap | `_LightWrap` | `0` = sert Lambert, `1` = gölge tarafına yayılan anime sarma. |
| | 1st/2nd/3rd Shadow Tint | `_MidShadowTint`, `_ShadowTint`, `_DeepShadowTint` | Katmanlara göre renk kayması (hue shift). |
| | Shadow Saturation Boost | `_ShadowSaturation` | Gölge katmanlarında canlılık çarpanı. |
| | Cast Shadow Depth | `_CastShadowStrength` | Düşen gölgelerin karanlık skorunu ne kadar düşüreceği. |
| | SSAO and Crevice Influence | `_AOInfluence` | Köşe ve oyuklarda ekstra gölge katmanı gücü. |
| | Underside Darkening | `_OverhangDarkening` | Aşağı bakan yüzleri ekstra karartma. |
| | Ambient GI Influence | `_AmbientInfluence` | Sahne `SampleSH` ortam ışığı katkısı. |
| **Anime Rim Light** | Enable Rim Light | `_UseRimLight` (`_RIMLIGHT`) | Keskin kenar ışığı. |
| | Rim Color / Threshold / Softness / Intensity | `_RimColor`, `_RimThreshold`, `_RimSoftness`, `_RimIntensity` | Kenar ışığının rengi, kalınlığı ve parlaklığı. |
| | Rim Sun Alignment | `_RimLightAlign` | `1` = sadece ışık gören kenarlarda, `0` = her yönde. |
| **Specular & Extras** | Enable Specular / Color / Size | `_SPECULAR`, `_SpecColor`, `_SpecularSize` | Keskin anime parlaması (yalnızca aydınlık bantlarda görünür). |
| | Enable Halftone Dots | `_HALFTONE` | İsteğe bağlı dünya uzayı çizgi roman noktaları (`_DotScale`, `_DotAngle`, `_HalftoneStrength`, `_HalftoneSoftness`). |
| | Enable Emission | `_UseEmission` (`_EMISSION`) | Işıma haritası ve HDR rengi. |

### URP Pass ve Uyumluluk
- **SRP Batcher uyumlu:** Tüm pass'ler ortak `HLSLINCLUDE` içindeki `UnityPerMaterial` `CBUFFER`'ını paylaşır.
- **Pass'ler:** `ForwardLit` (`UniversalForward`, Forward & Forward+ ek ışıklar dahil), `ShadowCaster`, `DepthOnly`, `DepthNormals` (`_GBUFFER_NORMALS_OCT` ve `_WRITE_RENDERING_LAYERS` destekli).
- **SSAO Ayarı (`Assets/Settings/PC_Renderer.asset`):** `InterleavedGradient` metodu seçilidir; böylece keskin cel bant sınırlarında BlueNoise kaynaklı kare-kare titreme oluşmaz. (`Samples: High`, `BlurQuality: High (Bilateral)`, `Intensity: 1.1`, `Radius: 0.45`, `AfterOpaque: false`, `Source: DepthNormals`.)

---

## Bölüm 2: ComicOutline (Ekran Konturu)

`ComicOutline`, `AnimeToon`'un yazdığı `DepthOnly` ve `DepthNormals` pass'lerini okuyarak dış hatları ve iç kenarları çizer.

### 2.1 Graph ve Materyaller
- Graph: `Assets/Shaders/ComicToon/ComicOutline.shadergraph` (`Assets/Shaders/ComicToon/ComicOutline.hlsl` kullanır).
- Materyaller: `M_ComicOutline_PC` (Thickness 2) ve `M_ComicOutline_Mobile` (Thickness 1).
- Renderer Feature (`PC_Renderer` ve `Mobile_Renderer`):
  - Injection Point: **Before Rendering Transparents**
  - Requirements: **Depth** ve **Normal** işaretli
  - **Fetch Color Buffer**: işaretli

### 2.2 Sorun Giderme
- **Gölge katmanları yeterince ayrışmıyorsa:** `_BandCount`'u `3–5`, `_ShadowSoftness`'ı `0.0–0.03`, `_AOInfluence`'ı `1.0–1.4` aralığında deneyin.
- **Köşe/oyuk bantları görünmüyorsa:** Active Quality seviyesinin `PC_Renderer` kullandığını ve `ScreenSpaceAmbientOcclusion` feature'ının açık olduğunu kontrol edin.
- **Kontur hiç yoksa:** `ComicOutline` Full Screen Pass Renderer Feature'da **Depth** ve **Normal** işaretli mi kontrol edin.
- **Çok fazla iç çizgi / gürültü varsa:** `M_ComicOutline_PC` üzerinde `Depth Sensitivity` veya `Normal Sensitivity` değerlerini büyütün.
