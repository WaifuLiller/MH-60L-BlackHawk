// The simulated bursts at a gun's muzzle: a box fixed to the barrel, the view ray followed through the 3D data. Up to six shots at once, each with its own
// burst, roll, lean and size; for each the light of all its phases over the time of this frame, so that every frame rate shows the same brightness.
Shader "HeliKit/GunFlash" {
 SubShader { Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Front
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 Texture3D _Vol; SamplerState sampler_Vol; Texture2D _Glow; SamplerState sampler_Glow;
 float4 _VolBox;      // z from, z to, half width, soot per metre at 1
 float4 _VolGrid;     // variants, phases, voxels along the barrel, voxels across
 float4 _BoxLow, _BoxHigh;
 float4 _ShotA[6];    // cos, sin of the roll, 1/length, 1/width (below 0: mirrored)
 float4 _ShotB[6];    // variant, brightness, lean x, lean y
 float4 _Now0[6], _Now1[6];   // how much of the frame each phase fills
 float4 _More;        // shots, gain, frame number
 struct v2f { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; nointerpolation float3 eye:TEXCOORD1; };
 v2f vert(float4 v:POSITION) { v2f o; float3 p=lerp(_BoxLow.xyz,_BoxHigh.xyz,step(0,v.xyz)); float4 w=mul(unity_ObjectToWorld,float4(p,1)); o.pos=mul(UNITY_MATRIX_VP,w); o.ray=w.xyz-_WorldSpaceCameraPos; o.eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz; return o; }
 float2 Look(uint v, uint p, float2 q, float z) { return _Vol.SampleLevel(sampler_Vol,float3((v+q.x)/_VolGrid.x,(p+q.y)/_VolGrid.y,z),0).rg; }
 float4 frag(v2f i):SV_Target {
  float3 rw=normalize(i.ray), rd=mul((float3x3)unity_WorldToObject,rw), ro=i.eye; float2 uv=ScreenAt(rw); float back=SceneDepth(uv)/dot(rw,_CamFwd);
  float3 inv=1/(rd+(abs(rd)<1e-6)*1e-6), a=(_BoxLow.xyz-ro)*inv, b=(_BoxHigh.xyz-ro)*inv, lo=min(a,b), hi=max(a,b); float t0=max(max(max(lo.x,lo.y),lo.z),.02), t1=min(min(min(hi.x,hi.y),hi.z),back);
  if (t1<=t0) discard;
  float per=length(rd), len=(t1-t0)*per, voxel=(_VolBox.y-_VolBox.x)/_VolGrid.z; float px=_PixelAngle*t0*per; int N=clamp((int)ceil(len/max(voxel*1.1,px)),6,32);
  float ds=len/N, dt=(t1-t0)/N, dither=frac(52.9829189*frac(dot(i.pos.xy+5.588238*_More.z,float2(.06711056,.00583715)))); int shots=(int)_More.x;
  float3 L=0; float T=1; float3 lit=(_Sun*.30+_Sky*.35+_Ground*.2)*.35;
  [loop] for (int j=0;j<N;j++) { float3 p=ro+rd*(t0+(j+dither)*dt); float3 e=0; float soot=0;
   [loop] for (int s=0;s<shots;s++) { float4 A=_ShotA[s], B=_ShotB[s]; float z=p.z*A.z; if (z<=_VolBox.x||z>=_VolBox.y) continue;
    float2 q=p.xy-B.zw*max(p.z,0); q=float2(q.x*A.x-q.y*A.y,q.x*A.y+q.y*A.x)*float2(A.w,abs(A.w))/_VolBox.z; if (max(abs(q.x),abs(q.y))>=1) continue; q=q*.5+.5; z=(z-_VolBox.x)/(_VolBox.y-_VolBox.x);
    [loop] for (int k=0;k<(int)_VolGrid.y;k++) { float4 four=k<4?_Now0[s]:_Now1[s]; float w=four[k&3]; if (w<.004) continue;
     float2 c=Look((uint)B.x,k,q,z); if (c.r+c.g<.004) continue; e+=w*B.y*_Glow.SampleLevel(sampler_Glow,float2(c.r,.5),0).rgb; soot+=w*c.g; } }
   float f=1-exp(-(soot*_VolBox.w)*ds), g=1-exp(-(e.r+.3*e.g)*_More.y*.32*ds); L+=T*(e*_More.y*ds+f*lit); T*=(1-f)*(1-g); }
  float d=t0; float clear=exp(-_HazeDensity*d); return float4(lerp(_Haze*(1-T),L,clear),1-T)*Through(uv,d); }
 ENDCG } } }
