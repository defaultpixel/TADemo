#ifndef UNITY_DECLARE_EXPOSURE_TEXTURE_INCLUDED
#define UNITY_DECLARE_EXPOSURE_TEXTURE_INCLUDED

#include "../Core/ShaderLibrary/Common.hlsl"
#include "ExposureFunctions.hlsl"

#ifdef _EXPOSURE
TYPED_TEXTURE2D(float2, _ExposureMultiplierTexture);
#endif
float GetPreExposureMultiplier()
{
#ifdef _EXPOSURE
    return GetPreExposureMultiplier(_ExposureMultiplierTexture);
#else
    return 1.0;
#endif
}

float GetInvPreExposureMultiplier()
{
#ifdef _EXPOSURE
    return GetInvPreExposureMultiplier(_ExposureMultiplierTexture);
#else
    return 1.0;
#endif
}
#endif
