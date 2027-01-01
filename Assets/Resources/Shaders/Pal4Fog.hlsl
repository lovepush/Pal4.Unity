// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The fog of the original (Fog.cs). How it grows with the depth is what Direct3D 9 does; who takes part in it follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
#ifndef PAL4_FOG
#define PAL4_FOG
float4 _PalFog; // 0 none, 1 grows with e, 2 with e and the square of the depth, 3 evenly; where it begins; 1 / its length; how dense it is
float4 _PalFogColor; // w: how much of the clouds is left
/// How much of a thing is left at this depth (along the line of sight of the camera, not from the eye).
float FogLeft(float z) { if (_PalFog.x < 0.5) return 1.0; float d = _PalFog.w * z; return saturate(_PalFog.x > 2.5 ? 1.0 - (z - _PalFog.y) * _PalFog.z : exp(-(_PalFog.x > 1.5 ? d * d : d))); }
half3 FogOver(half3 c, float left) { return lerp(_PalFogColor.rgb, c, left); }
#endif
