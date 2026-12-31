// Shared by the lamps outside (HeliKit/src/Lamps.cs). Lamp space: the lamp in the middle, z the way it shines, metres.
float4 _Colour;     // rgb: of its light
float4 _Shape;      // lamp with a reflector: x, y the hot spot's and the spill's width (tangent of the angle), z how much of it is spill, w how far behind the lens its rays seem to meet (m). Bare lamp: x, y cosines where its sector ends and is full, z what still shows outside it, w -1
float4 _Now;        // x: how bright it burns, y: against what the eye or camera is used to by now, z: light scattered, w: light lost, per metre of air
#define _Reflector (_Shape.w >= 0.0)
// Its strength in a direction, 1 the most. c: cosine of the angle to where it points.
float Sends(float c) {
 if (_Reflector) { if (c <= 0.02) return 0.0; float t2 = 1.0/(c*c) - 1.0; return (1.0-_Shape.z)*exp(-t2/(_Shape.x*_Shape.x)) + _Shape.z*exp(-t2/(_Shape.y*_Shape.y)); }
 return lerp(_Shape.z, 1.0, smoothstep(_Shape.x, _Shape.y, c)*(0.55 + 0.45*c*c)); }
// Smooth end for what is brighter than any screen: the game's bloom takes everything over its threshold, as many times as it is brighter.
float3 Tame(float3 L, float most) { float m = max(L.r, max(L.g, L.b)); return L*(most/(most + m)); }
