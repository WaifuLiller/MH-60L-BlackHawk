// Empty cases and links: the particles' meshes, drawn out along their way past the camera as an exposure of a hundredth of a second would.
Shader "HeliKit/GunBits" {
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite On ZTest LEqual Cull Back
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 float3 _Colour, _CamVel; float _Exposure, _Shine; float4 _Fire, _FireC;
 struct app { float4 v:POSITION; float3 n:NORMAL; float4 a:TEXCOORD0; float2 b:TEXCOORD1; };      // a.xyz the middle, a.w b.xy the speed
 struct v2f { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 w:TEXCOORD1; nointerpolation float solid:TEXCOORD2; };
 v2f vert(app i) { v2f o; float3 p=mul(unity_ObjectToWorld,i.v).xyz, c=mul(unity_ObjectToWorld,float4(i.a.xyz,1)).xyz, m=(mul((float3x3)unity_ObjectToWorld,float3(i.a.w,i.b))-_CamVel)*_Exposure;
  float3 z=normalize(c-_WorldSpaceCameraPos); m-=z*dot(m,z); float l=length(m); if (l>1e-5) p+=m*.5*clamp(dot(p-c,m)/(l*.02),-1,1);
  o.w=p; o.n=UnityObjectToWorldNormal(i.n); o.solid=.045/(.045+l); o.pos=mul(UNITY_MATRIX_VP,float4(p,1)); return o; }
 float4 frag(v2f i):SV_Target { float3 n=normalize(i.n), e=_WorldSpaceCameraPos-i.w; float d=length(e); e/=d; float3 h=normalize(e+_ToSun), f=_Fire.xyz-i.w; float ff=dot(f,f); f/=sqrt(ff+1e-4);
  float up=.5+.5*reflect(-e,n).y; float3 L=_Colour*(_Sun*(.45*saturate(dot(n,_ToSun))+_Shine*pow(saturate(dot(n,h)),24))+lerp(_Ground,_Sky,up)*.9+_FireC.rgb*_Fire.w*(.2+.6*saturate(dot(n,f)))/(ff+.12));
  return float4(lerp(_Haze,L,exp(-_HazeDensity*d))*i.solid,i.solid)*Through(i.pos.xy/_ScreenParams.xy,d); }
 ENDCG } } }
