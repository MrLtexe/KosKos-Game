// Çizgi roman konturu için Shader Graph Custom Function (ComicOutline.shadergraph, Fullscreen graph kullanır).
// Derinlik ve yüzey normali farkından kenar bulur: dış hatlar + objelerin iç kenarları. Küp köşelerinde kopmaz.
// Full Screen Pass Renderer Feature'da Requirements = Depth + Normal seçili olmalı. Kurulum: docs/comic-toon-shader-setup.md
// Not: perspektif kamera varsayılır (oyunun kamerası perspektif).
#ifndef COMIC_OUTLINE_INCLUDED
#define COMIC_OUTLINE_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
#endif

// Edge: 1 = kontur, 0 = kontur yok.
// Thickness: çizgi kalınlığı (piksel, 1..4; tam sayı adımlarla etkili olur). DepthSensitivity: göreli derinlik sıçraması eşiği (0.15 = %15).
// NormalSensitivity: yüzey yönü değişimi eşiği (iç kenarlar). MaxDepth: bundan uzak pikseller çizilmez (gökyüzü / ufuk).
void EdgeDetect_float(float2 UV, float Thickness, float DepthSensitivity, float NormalSensitivity, float MaxDepth, out float Edge)
{
#if defined(SHADERGRAPH_PREVIEW)
    Edge = 0.0;
#else
    // Çapraz 4 örnek (Roberts-cross). Kaydırma tam texel sayısı olmalı: derinlik/normal dokusu nokta örneklenir,
    // yarım texel örnekleri sınıra denk gelip çizgiyi titretir ya da kaybeder. En az 1 texel; render scale'de de doğru kalsın diye texel boyutu kullanılır
    float2 o = max(1.0, round(Thickness * 0.5)) * _CameraDepthTexture_TexelSize.xy;
    float2 uv0 = UV + float2(-o.x, -o.y);
    float2 uv1 = UV + float2( o.x,  o.y);
    float2 uv2 = UV + float2( o.x, -o.y);
    float2 uv3 = UV + float2(-o.x,  o.y);

    float d0 = LinearEyeDepth(SampleSceneDepth(uv0), _ZBufferParams);
    float d1 = LinearEyeDepth(SampleSceneDepth(uv1), _ZBufferParams);
    float d2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
    float d3 = LinearEyeDepth(SampleSceneDepth(uv3), _ZBufferParams);

    // En yakın örnek: obje gökyüzünün önündeyse dış hattı yine çizilir, sadece gökyüzü pikselleri atlanır
    float nearest = min(min(d0, d1), min(d2, d3));
    if (nearest > MaxDepth)
    {
        Edge = 0.0;
        return;
    }

    // Derinlik farkı en yakın derinliğe bölünür: uzaktaki objelerde çizgi kalınlaşmasın / çoğalmasın
    float depthDiff = sqrt((d1 - d0) * (d1 - d0) + (d3 - d2) * (d3 - d2)) / max(nearest, 1e-3);

    float3 n0 = SampleSceneNormals(uv0);
    float3 n1 = SampleSceneNormals(uv1);
    float3 n2 = SampleSceneNormals(uv2);
    float3 n3 = SampleSceneNormals(uv3);
    float normalDiff = sqrt(dot(n1 - n0, n1 - n0) + dot(n3 - n2, n3 - n2));

    Edge = saturate(step(DepthSensitivity, depthDiff) + step(NormalSensitivity, normalDiff));
#endif
}

#endif
