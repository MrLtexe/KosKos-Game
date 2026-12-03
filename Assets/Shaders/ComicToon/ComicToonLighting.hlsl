// Çizgi roman toon shader'ı için Shader Graph Custom Function'ları (ComicToon.shadergraph kullanır).
// Her fonksiyon Custom Function düğümünde "File" modu ile seçilir; düğümdeki Name alanına "_float" olmadan yazılır (ör. MainLightToon).
// Kurulum tarifi: docs/comic-toon-shader-setup.md
#ifndef COMIC_TOON_LIGHTING_INCLUDED
#define COMIC_TOON_LIGHTING_INCLUDED

// Önizlemede URP ışık kütüphanesi yok; oyunda ana ışık ve gölge için gerekli
#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif

// Ana (yönlü) ışığın yönü, rengi ve bu noktaya düşen gölge (0 = tam gölge, 1 = gölge yok).
// Gölge için graph'ta Graph Settings > "Keep Lighting Variants" açık olmalı (URP'nin gölge keyword'lerini ekler).
void MainLightToon_float(float3 WorldPos, out float3 Direction, out float3 Color, out float ShadowAtten)
{
#if defined(SHADERGRAPH_PREVIEW)
    // Shader Graph önizlemesi: sabit, sağ üstten gelen beyaz ışık (önizleme pembe olmasın)
    Direction = normalize(float3(0.5, 0.5, -0.5));
    Color = float3(1.0, 1.0, 1.0);
    ShadowAtten = 1.0;
#else
    float4 shadowCoord = TransformWorldToShadowCoord(WorldPos);
    Light mainLight = GetMainLight(shadowCoord);
    Direction = mainLight.direction;
    Color = mainLight.color;
    ShadowAtten = mainLight.shadowAttenuation;
#endif
}

// İki tonlu aydınlık: 0 = gölge tarafı, 1 = aydınlık taraf. Başka objenin düşürdüğü gölge de "gölge tarafı" sayılır.
// Threshold: geçişin yeri (-1..1, yüzeyin ışığa bakma açısı). Softness: geçişin yarı genişliği (0 = bıçak gibi keskin).
void ToonRamp_float(float3 Normal, float3 LightDir, float ShadowAtten, float Threshold, float Softness, out float Lit)
{
    float ndotl = dot(normalize(Normal), normalize(LightDir));
    // Gölge düşen yer ışığa baksa bile karanlık kalsın
    float x = min(ndotl, ShadowAtten);
    // Softness 0 iken smoothstep sıfıra bölmesin
    float soft = max(Softness, 1e-4);
    Lit = smoothstep(Threshold - soft, Threshold + soft, x);
}

// Çok bantlı aydınlık: 0 = en koyu bant, 1 = en açık bant; aradaki bantlar eşit adımlarla.
// BandCount 2 iken ToonRamp ile birebir aynıdır (tek sınır Threshold'da). 3 ve üstünde Threshold ile tam aydınlık (1) arasına ek sınırlar konur.
// Renk graph'ta lerp(Gölge, Ana Renk, Lit) ile seçildiği için ara bantlar otomatik olarak ana renk ile gölge rengi arasındaki tonlar olur.
// Bant hesabı (ToonBands ve ek ışıklar ortak kullanır): x'i BandCount banda böler, 0..1 döndürür
float ComicToonBandValue(float x, float Threshold, float Softness, float BandCount)
{
    float soft = max(Softness, 1e-4);
    // Bant sayısı tam sayı ve en az 2
    int bands = max(2, (int)round(BandCount));
    int edges = bands - 1;

    float lit = 0.0;
    [loop]
    for (int i = 0; i < edges; i++)
    {
        // Sınırlar: Threshold'dan başlayıp 1'e doğru eşit aralıklarla
        float edge = Threshold + (1.0 - Threshold) * ((float)i / (float)edges);
        lit += smoothstep(edge - soft, edge + soft, x);
    }
    return lit / (float)edges;
}

void ToonBands_float(float3 Normal, float3 LightDir, float ShadowAtten, float Threshold, float Softness, float BandCount, out float Lit)
{
    float ndotl = dot(normalize(Normal), normalize(LightDir));
    // Gölge düşen yer ışığa baksa bile en koyu bantta kalsın
    float x = min(ndotl, ShadowAtten);
    Lit = ComicToonBandValue(x, Threshold, Softness, BandCount);
}

#if !defined(SHADERGRAPH_PREVIEW)
// Tek bir ek ışığın toon katkısı: yön, mesafe zayıflaması ve gölge birlikte bantlanır, böylece ışık lekesi keskin sınırlı olur
void ComicToonAccumulateLight(Light light, float3 n, float Threshold, float Softness, float BandCount, inout float3 color, inout float lit)
{
    float x = saturate(dot(n, light.direction)) * light.distanceAttenuation * light.shadowAttenuation;
    // Ek ışıkta x hiç ışık yokken 0'dır: eşik eksiye çekilmişse (ana ışıkta gölgeyi daraltmak için) ışık ulaşmayan yerler de
    // aydınlık sayılırdı. Bu yüzden ek ışıklar için eşik en az MinAdditionalThreshold
    const float MinAdditionalThreshold = 0.05;
    float b = ComicToonBandValue(x, max(Threshold, MinAdditionalThreshold), Softness, BandCount);
    color += light.color * b;
    lit = max(lit, b);
}
#endif

// Ek ışıklar (Point / Spot, ana ışık dışındaki Directional): ışık renginde, keskin sınırlı aydınlık lekeleri.
// Color: ışıkların toplam rengi (graph'ta Base Color ile çarpılıp sonuca eklenir). Lit: en güçlü ek ışığın bant değeri (0..1),
// halftone noktalarını küçültmek için kullanılır (lamba altında koyu nokta kalmasın).
// Ek ışık yoksa ya da önizlemedeyse Color = 0, Lit = 0 döner: sadece ana ışıklı görünüm hiç değişmez.
// PC (Forward+) ve mobil (Forward) renderer'larında çalışır; keyword'leri graph'taki "Keep Lighting Variants" sağlar.
void AdditionalLightsToon_float(float3 WorldPos, float3 Normal, float Threshold, float Softness, float BandCount, out float3 Color, out float Lit)
{
    Color = float3(0.0, 0.0, 0.0);
    Lit = 0.0;
#if !defined(SHADERGRAPH_PREVIEW) && defined(_ADDITIONAL_LIGHTS)
    float3 n = normalize(Normal);

    // Forward+ ışık döngüsü ekrandaki konumu ister
    InputData inputData = (InputData)0;
    inputData.positionWS = WorldPos;
    float4 screenPos = ComputeScreenPos(TransformWorldToHClip(WorldPos));
    inputData.normalizedScreenSpaceUV = screenPos.xy / screenPos.w;

    uint pixelLightCount = GetAdditionalLightsCount();

  #if USE_CLUSTER_LIGHT_LOOP
    // Forward+: ana ışık dışındaki Directional ışıklar ayrı listede
    [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
    {
        ComicToonAccumulateLight(GetAdditionalLight(dirIndex, WorldPos, half4(1, 1, 1, 1)), n, Threshold, Softness, BandCount, Color, Lit);
    }
  #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        ComicToonAccumulateLight(GetAdditionalLight(lightIndex, WorldPos, half4(1, 1, 1, 1)), n, Threshold, Softness, BandCount, Color, Lit);
    LIGHT_LOOP_END
#endif
}

// Halftone (baskı noktası) maskesi: 1 = nokta (gölge rengi), 0 = taban renk.
// Noktalar dünya uzayında: kamera kayarken objenin üzerinde kaymaz. Düzlem yüzeyin baskın normal eksenine göre seçilir
// (yan yüz ZY, üst/alt yüz XZ, ön/arka yüz XY) — böylece küplerin her yüzünde noktalar yuvarlak kalır.
// Lit: 1 = tam aydınlık (nokta yok), 0 = tam gölge (en büyük noktalar). DotScale: metre başına nokta sayısı. DotAngle: ızgara açısı (derece).
// Strength: en büyük nokta boyutu (1 = noktalar birbirine değer, 1'in üstü gölgeyi tamamen kaplamaya başlar).
void Halftone_float(float3 WorldPos, float3 WorldNormal, float Lit, float DotScale, float DotAngle, float Strength, out float Mask)
{
    float3 n = abs(normalize(WorldNormal));
    float2 p;
    if (n.x >= n.y && n.x >= n.z) p = WorldPos.zy;
    else if (n.y >= n.z) p = WorldPos.xz;
    else p = WorldPos.xy;

    // Izgarayı döndür (baskıdaki gibi çapraz noktalar)
    float s, c;
    sincos(radians(DotAngle), s, c);
    p = float2(c * p.x - s * p.y, s * p.x + c * p.y) * DotScale;

    // Hücre merkezine uzaklık; nokta yarıçapı karanlık arttıkça büyür
    float d = length(frac(p) - 0.5);
    float radius = saturate(1.0 - Lit) * Strength * 0.5;
    // Kenar yumuşatma: ekranda yaklaşık bir piksel
    float aa = max(fwidth(d), 1e-4);
    Mask = (1.0 - smoothstep(radius - aa, radius + aa, d)) * step(1e-4, radius);
}

// Keskin, küçük parlama maskesi (Blinn yarı vektörü). Size: 0.8..1 (1'e yakın = daha küçük parlama).
void ToonSpecular_float(float3 Normal, float3 LightDir, float3 ViewDir, float Size, out float Mask)
{
    float3 h = normalize(normalize(LightDir) + normalize(ViewDir));
    float ndoth = saturate(dot(normalize(Normal), h));
    float aa = max(fwidth(ndoth), 1e-4);
    Mask = smoothstep(Size - aa, Size + aa, ndoth);
}

#endif
