// Shared by the gun effects. Everything is worked out from the camera that is drawing: the game's view and its target camera both show the guns.
float3 _ToSun, _Sun, _Sky, _Ground, _Haze; float _HazeDensity, _Clouds;
#define _CamFwd (-UNITY_MATRIX_V[2].xyz)
#define _PixelAngle (2/(abs(UNITY_MATRIX_P[1][1])*_ScreenParams.y))
Texture2D _CameraDepthTexture;
// Where on the screen a direction lies, whatever the size the game renders at.
float2 ScreenAt(float3 rd) { float4 s=ComputeScreenPos(mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,rd),1))); return s.xy/s.w; }
float SceneDepth(float2 uv) { uint w,h; _CameraDepthTexture.GetDimensions(w,h); if (w<64) return 1e6; return LinearEyeDepth(_CameraDepthTexture.Load(int3(min(uv*float2(w,h),float2(w-1,h-1)),0)).r); }
// How much of what is this far off shows through the game's volumetric clouds.
sampler3D _VC_CloudDepthTexture; float4 _VC_CloudDepthParams; float _VC_MaxDistance, _VC_RenderedCloudEnabled;
float Through(float2 uv, float far) {
 if (_VC_RenderedCloudEnabled < 0.5 || _Clouds < 0.5) return 1.0;
 float w = pow(saturate(far / max(_VC_MaxDistance, 1.0)), _VC_CloudDepthParams.w);
 float here = tex3Dlod(_VC_CloudDepthTexture, float4(uv, w, 0.0)).r, eye = tex3Dlod(_VC_CloudDepthTexture, float4(uv, 0.0, 0.0)).r;
 return saturate(eye > 0.5 ? here : exp(-max(here, 0.0))); }
