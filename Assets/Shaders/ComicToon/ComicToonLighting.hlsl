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
void ToonBands_float(float3 Normal, float3 LightDir, float ShadowAtten, float Threshold, float Softness, float BandCount, out float Lit)
{
    float ndotl = dot(normalize(Normal), normalize(LightDir));
    // Gölge düşen yer ışığa baksa bile en koyu bantta kalsın
    float x = min(ndotl, ShadowAtten);
    float soft = max(Softness, 1e-4);
    // Bant sayısı tam sayı ve en az 2
    int bands = max(2, (int)round(BandCount));
    int edges = bands - 1;

    Lit = 0.0;
    [loop]
    for (int i = 0; i < edges; i++)
    {
        // Sınırlar: Threshold'dan başlayıp 1'e doğru eşit aralıklarla
        float edge = Threshold + (1.0 - Threshold) * ((float)i / (float)edges);
        Lit += smoothstep(edge - soft, edge + soft, x);
    }
    Lit /= (float)edges;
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
