// The smoke round a gun as small moving 3D pictures (smoke_*.vol, format in E:\UH60\smoke2\out\README.md): the plume at the muzzle, what curls off hot barrels, the leak at the breech.
// The view ray is followed through a box that may be skewed; between two pictures the smoke is moved on by its own speed, not faded over. One draw call for each.
Shader "HeliKit/GunWisp" {
 SubShader { Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Front
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 Texture3D _D0,_D1,_M0,_M1; SamplerState sampler_linear_clamp;
 float4 _Low, _High;      // the box in the file's axes; .w: size of a voxel; how thick (extinction per metre at 1)
 float4 _BoxY;            // y0, y1, ya, zb
 float4 _BoxX, _BoxZ;     // centre at both ends, half width at both ends
 float4 _Now;             // between the two pictures 0..1; metres between them at speed 1; number of the frame; how much of the sun it throws back
 float4 _Sway;            // bent aside by this much times y squared (x, z); shown up to this y and from this y on
 float4 _Edge;            // how soft those two ends are
 float4x4 _ToFile; float3 _Origin, _Tint; float4 _Fire, _FireC;
 struct v2f { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
 v2f vert(float4 v:POSITION) { v2f o; float4 w=mul(unity_ObjectToWorld,float4(v.xyz,1)); o.pos=mul(UNITY_MATRIX_VP,w); o.ray=w.xyz-_WorldSpaceCameraPos; return o; }
 float3 Inv(float3 p) { float t=(p.y-_BoxY.x)/(_BoxY.y-_BoxY.x); if (t<0||t>1) return -1; float b=1-_BoxY.z, v=b<1e-4?t:(sqrt(_BoxY.z*_BoxY.z+4*b*t)-_BoxY.z)/(2*b);
  return float3((p.x-lerp(_BoxX.x,_BoxX.y,v))/lerp(_BoxX.z,_BoxX.w,v)*.5+.5,v,(p.z-lerp(_BoxZ.x,_BoxZ.y,v)-_BoxY.w*v*v)/lerp(_BoxZ.z,_BoxZ.w,v)*.5+.5); }
 bool Out(float3 u) { return any(u<0)||any(u>1); }
 float D0(float3 p) { float3 u=Inv(p); return Out(u)?0:_D0.SampleLevel(sampler_linear_clamp,u,0).r; }
 float D1(float3 p) { float3 u=Inv(p); return Out(u)?0:_D1.SampleLevel(sampler_linear_clamp,u,0).r; }
 float3 Bent(float3 p) { p.xz-=_Sway.xy*p.y*abs(p.y); return p; }
 float Ends(float y) { return smoothstep(_Sway.w-_Edge.y,_Sway.w+_Edge.y,y)*(1-smoothstep(_Sway.z-_Edge.x,_Sway.z+_Edge.x,y)); }
 float4 frag(v2f i):SV_Target {
  float3 rw=normalize(i.ray), rd=mul((float3x3)_ToFile,rw), ro=mul((float3x3)_ToFile,_WorldSpaceCameraPos-_Origin); float2 uv=ScreenAt(rw); float back=SceneDepth(uv)/dot(rw,_CamFwd);
  float3 inv=1/(rd+(abs(rd)<1e-6)*1e-6), a=(_Low.xyz-ro)*inv, b=(_High.xyz-ro)*inv, lo=min(a,b), hi=max(a,b); float t0=max(max(max(lo.x,lo.y),lo.z),.03), t1=min(min(min(hi.x,hi.y),hi.z),back);
  if (t1<=t0) discard;
  float per=length(rd), len=(t1-t0)*per, ds=max(max(_Low.w,_PixelAngle*t0*per),len/72), dt=ds/per; float dither=frac(52.9829189*frac(dot(i.pos.xy+5.588238*_Now.z,float2(.06711056,.00583715))));
  float3 sd=mul((float3x3)_ToFile,_ToSun); sd/=max(length(sd),1e-4); float f=_Now.x, sig=_High.w, c=dot(rw,_ToSun), g=.55, ph=lerp(1,min((1-g*g)/pow(1+g*g-2*g*c,1.5),4),.45);
  float3 E=0; float T=1, first=-1, t=t0+dither*dt; float3 fire=mul((float3x3)_ToFile,_Fire.xyz-_Origin);
  bool gap=true; [loop] for (int k=0;k<96&&t<t1;k++) { float3 q=ro+rd*t, p=Bent(q), u=Inv(p); if (Out(u)) { t+=dt; continue; }
   float4 m0=_M0.SampleLevel(sampler_linear_clamp,u,0), m1=_M1.SampleLevel(sampler_linear_clamp,u,0); float ends=Ends(q.y); if (max(m0.a,m1.a)<.004||ends<.003) { t+=dt*3.5; gap=true; continue; }
   if (gap) { gap=false; if (k>0&&t-dt*2.5>t0) { t-=dt*2.5; continue; } }      // the big step may have gone past the edge
   float3 v=(lerp(m0.rgb,m1.rgb,f)*2-1)*_Now.y; float d0=D0(p-v*f), d1=D1(p+v*(1-f)), d=lerp(d0*d0,d1*d1,f)*ends; 
   if (d>.0004) { float s1=D0(p+sd*.022), s2=D1(p+sd*.08); float od=sig*(s1*s1*.045+s2*s2*.10), sh=exp(-.8*od)*.75+.25*exp(-.2*od); float al=1-exp(-d*sig*ds); float3 h=fire-q; if (first<0) first=t;
    float3 L=_Sun*_Now.w*ph*sh+_Sky*(.35+.35*sh)+_Ground*.28+_FireC.rgb*_Fire.w/(dot(h,h)+.12)*.9; E+=T*al*L; T*=1-al; if (T<.02) break; }
   t+=dt; }
  float o=1-T; if (o<.0008) discard; E*=_Tint;
  // Steps of the game's picture: see GunSmoke.shader. Only what is thinner than one of them is drawn in some pixels only.
  float thin=.012; if (o<thin) { if (frac(52.9829189*frac(dot(i.pos.xy+float2(5.588238,3.1127)*(_Now.z+17),float2(.06711056,.00583715))))*thin>=o) discard; E*=thin/o; o=thin; }
  first=max(first,t0); return float4(lerp(_Haze*o,E,exp(-_HazeDensity*first)),o)*Through(uv,first); }
 ENDCG } } }
