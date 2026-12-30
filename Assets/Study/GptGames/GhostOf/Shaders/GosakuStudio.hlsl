#ifndef GOSAKU_STUDIO_INCLUDED
#define GOSAKU_STUDIO_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// The capture was rendered into an SDR composition buffer. The display camera
// performs the final Rec.709 transfer after blending the ink and type layers.
float _GosakuStudio;
float4 _GosakuJitter;
float _GosakuMode;
float _GosakuRegistration;
float _GosakuRawMaples;
float4 _GosakuKey;
float4 _GosakuKeyColour;
float4 _GosakuControl;

TEXTURE2D(_Response);
SAMPLER(sampler_Response);
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
#define READ(map, uv) SAMPLE_TEXTURE2D(map, sampler_BaseMap, uv)

struct VertexIn
{
    float3 pos : POSITION;
    half3 normal : NORMAL;
    half4 tangent : TANGENT;
    float2 uv : TEXCOORD0;
    float4 capture : TEXCOORD1;
    half4 occlusion : COLOR;
};
struct PixelIn
{
    float4 pos : SV_POSITION;
    float2 uv : TEXCOORD0;
    float4 capture : TEXCOORD1;
    float3 world : TEXCOORD2;
    half3 normal : TEXCOORD3;
    half4 tangent : TEXCOORD4;
    half4 occlusion : COLOR0;
};
PixelIn Vertex(VertexIn v)
{
    PixelIn o;
    o.world = TransformObjectToWorld(v.pos);
    o.pos = TransformWorldToHClip(o.world);
    o.pos.xy += _GosakuJitter.xy * o.pos.w;
    o.normal = TransformObjectToWorldNormal(v.normal);
    o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w*GetOddNegativeScale());
    o.uv = v.uv;
    o.capture = v.capture;
    o.occlusion = v.occlusion;
    return o;
}
float3 Display(float3 value)
{
    return _GosakuStudio > 0.5 ? value : SRGBToLinear(saturate(value));
}
float3 LightDirection()
{
    return _GosakuStudio > .5 ? _GosakuKey.xyz : normalize(float3(-.72,.5,-.46));
}
float3 LampColour()
{
    return _GosakuStudio > .5 ? _GosakuKeyColour.rgb : 1.0;
}
// BC5 encodes the rotated, signed square roots of an L1-projected normal.
float3 UnpackRelief(float2 rg, float strength)
{
    float2 v = rg*2-1;
    v *= abs(v);
    float2 xy = float2(v.x+v.y,v.x-v.y)*0.5;
    return float3(strength*xy,max(.001,1-abs(xy.x)-abs(xy.y)));
}
float3 FrameNormal(PixelIn i, float3 s, float facing)
{
    float3 n=normalize(i.normal);
    float3 t=normalize(i.tangent.xyz-n*dot(n,i.tangent.xyz));
    float3 b=cross(n,t) * i.tangent.w;
    return normalize(t*s.x+b*s.y+facing*n*s.z);
}
float2 OriginalPixel(float4 src)
{
    // The original sample is offset by (-7/8,+7/8) at 3840 x 2160.
    return src.xy/src.z * float2(1920,-1080) + float2(1920.875,1079.125);
}
float3 Reproject(float3 colour, float4 src, float amount)
{
    // A log-exposure field, never a replacement colour. UVs remain attached
    // to each deformed vertex. Depth rejects concealed surfaces as the pose turns.
    float2 uv=(OriginalPixel(src)-float2(1264,368))/float2(896,1632);
    float2 pixel=uv*float2(896,1632);
    float footprint=max(length(ddx(pixel)),length(ddy(pixel)));
    float detail=smoothstep(.67,.985,footprint);
    float4 filtered=SAMPLE_TEXTURE2D_LOD(_Response,sampler_Response,uv,0);
    int2 at=clamp(int2(floor(pixel)),int2(0,0),int2(895,1631));
    float4 nearest=LOAD_TEXTURE2D(_Response,at);
    float4 gain=lerp(filtered,nearest,detail);
    float depth=1-smoothstep(.008,.035,abs(gain.w-src.z));
    float influence=lerp(.42,1,smoothstep(.18,.91,footprint))*depth*saturate(amount*_GosakuRegistration) * (all(uv>=0)&&all(uv<=1)?1:0);
    return max(0,(colour+.025)*exp2(gain.rgb*influence)-.025);
}
float4 FinishSurface(PixelIn i,float3 srgb,float3 albedo,float3 n,float3 masks,float response,float kind)
{
    if (_GosakuStudio < .5) return float4(SRGBToLinear(saturate(srgb)),1);
    if (_GosakuMode < .5) return float4(saturate(Reproject(srgb,i.capture,response)),1);
    if (_GosakuMode < 1.5) return float4(saturate(srgb),1);
    if (_GosakuMode < 2.5) return float4(saturate(albedo),1);
    if (_GosakuMode < 3.5) return float4(n*.5+.5,1);
    if (_GosakuMode < 4.5) return float4(saturate(masks),1);
    if (_GosakuMode < 5.5) return float4(i.occlusion.rrr,1);
    if (_GosakuMode < 6.5) return float4(i.capture.z,kind,0,1);
    if (_GosakuMode < 7.5) return float4(frac(i.uv),0,1);
    return float4(.1,.12,.15,1);
}
#endif

