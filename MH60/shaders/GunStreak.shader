// The first metre or so of a tracer round: a thin, slightly crooked pale streak that lights up with the round and dies in a few milliseconds. The light of the
// whole frame is worked out in one go: what the round reaches at time s/v burns from then on with a falling glow.
Shader "HeliKit/GunStreak" {
 SubShader { Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 float4 _LineA[6];    // from, length, seed, brightness
 float4 _LineB[6];    // age at the start and end of the frame, 1/frame, lean seed
 float4 _LineC;       // speed, how long it glows, width
 struct v2f { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; nointerpolation float2 more:TEXCOORD1; };
 float H(float n) { return frac(sin(n*12.9898+3.7)*43758.5453); }
 float2 Kink(float x, float seed) { float i=floor(x), f=x-i; f=lerp(f,f*f*(3-2*f),.6); return lerp(float2(H(i+seed*91.7),H(i*1.7+seed*53.1+9)),float2(H(i+1+seed*91.7),H((i+1)*1.7+seed*53.1+9)),f)*2-1; }
 float3 At(float s, float4 A) { float d=s*A.y; return float3((Kink(d*2.7+A.z*7,A.z)*.030+Kink(d*7.3+3,A.z+.37)*.011)*smoothstep(-.1,.6,s),A.x+d); }
 v2f vert(float3 v:POSITION) { v2f o; uint k=(uint)v.z; float4 A=_LineA[k], B=_LineB[k]; float s=v.x;
  float3 p=mul(unity_ObjectToWorld,float4(At(s,A),1)).xyz, q=mul(unity_ObjectToWorld,float4(At(s+.03,A),1)).xyz, e=p-_WorldSpaceCameraPos; float d=length(e); float3 side=normalize(cross(q-p,e)+1e-6);
  float thick=_LineC.z*length(unity_ObjectToWorld._m02_m12_m22)*smoothstep(-.03,.10,s)*(.16+.84*pow(saturate(1-s),1.7))*(.75+.5*H(floor(s*12)+A.z*31)), w=max(thick,.9*_PixelAngle*d);
  float at=s*A.y/_LineC.x, t=_LineC.y; float lit=t*(exp(-max(B.x-at,0)/t)-exp(-max(B.y-at,0)/t))*B.z;
  o.uv=float3(s,v.y,A.w*lit*thick/w*smoothstep(0,.06,s)*(1-smoothstep(.5,1,s))*exp(-2.6*s)*(.7+.6*H(floor(s*7)+A.z*17))); o.more=float2(d,0); o.pos=mul(UNITY_MATRIX_VP,float4(p+side*v.y*w*5,1)); if (A.w<=0) o.pos=float4(0,0,-1,1); return o; }
 float4 frag(v2f i):SV_Target { float y=i.uv.y*5, g=exp(-y*y*2.2), h=saturate(exp(-abs(y)*.95)-.0087); float2 uv=i.pos.xy/_ScreenParams.xy;
  float3 c=lerp(float3(1,.60,.22),float3(1,.30,.13),smoothstep(.15,.8,i.uv.x))*g+float3(1,.12,.05)*h*h*1.1; float s=exp(-_HazeDensity*i.more.x)*Through(uv,i.more.x); return float4(c*i.uv.z,1-exp(-c.r*i.uv.z*.5))*s; }
 ENDCG } } }
