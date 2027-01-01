#ifndef UNIVERSAL_LIT_FEATURES_INCLUDED
#define UNIVERSAL_LIT_FEATURES_INCLUDED
// Feature-state queries (*Available()) for every shader_feature the Lit and ComplexLit shaders use.
// One include per feature axis; see the individual headers in Shaders/Utils/.

#include "Utils/Emission.hlsl"
#include "Utils/AlphaBlend.hlsl"
#include "Utils/MetallicSpecGloss.hlsl"
#include "Utils/SpecularHighlights.hlsl"
#include "Utils/EnvironmentReflections.hlsl"
#include "Utils/OcclusionMap.hlsl"
#include "Utils/ClearCoat.hlsl"
#include "Utils/SpecGloss.hlsl"
#include "Utils/ReceiveShadows.hlsl"

#endif // UNIVERSAL_LIT_FEATURES_INCLUDED
