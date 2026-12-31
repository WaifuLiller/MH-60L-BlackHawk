// What a lamp does in the eye or camera: a point no smaller than a pixel however far it is, and round it the soft veil every lens and eye has, falling off with the square of the angle (Stiles-Holladay).
// A camera's doing, not something in the air: it has no size in metres, nothing can cut it, and it goes softly as the lamp goes behind something.
Shader "HeliKit/LampGlare" {
 Properties { _Size ("How big the lamp is, m", Vector) = (.03,0,0,0) _Eye ("Strength towards the eye", Float) = 8 _Seed ("", Float) = 0 _Veil ("How much veil", Float) = 1 }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One One ZWrite Off ZTest Always Cull Off
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 #include "LampCommon.cginc"
 float4 _Size; float _Eye, _Seed, _Veil;
 struct v2f { float4 pos:SV_POSITION; float2 q:TEXCOORD0; nointerpolation float4 k:TEXCOORD1; };      // q: angle off the lamp, radians. k: light at the eye, widest angle, how much of a point it is, a pixel
 v2f vert(uint id:SV_VertexID) { v2f o; o.pos=float4(2,2,2,1); o.q=0; o.k=0;
  float3 at=unity_ObjectToWorld._m03_m13_m23, to=at-_WorldSpaceCameraPos; float d=length(to); float3 vp=mul(UNITY_MATRIX_V,float4(at,1)).xyz; if (vp.z>-.08) return o;
  float3 z=normalize(unity_ObjectToWorld._m02_m12_m22), dir=to/d; float px=_PixelAngle, sends=Sends(dot(-dir,z));
  // How much of the lamp shows: 24 looks at what stands in front, spread over the lamp and never closer together than a pixel or so. Its own glass and holder, a hand's breadth, do not count; far away, where a pixel holds metres of helicopter, neither does what is that near to it, or the lamp would twinkle from pixel to pixel.
  float4 c=mul(UNITY_MATRIX_P,float4(vp,1)); float2 uv=ComputeScreenPos(c).xy/c.w; float wide=max(_Size.x/d,px*1.6), see=0, own=max(_Size.x*2.2,d*max(.0015,px*3)), asp=abs(UNITY_MATRIX_P[0][0]/UNITY_MATRIX_P[1][1]);
  [loop] for (int i=0;i<24;i++) { float a=i*2.39996, r=sqrt((i+.5)/24)*wide; float2 p=uv+float2(cos(a)*asp,sin(a))*r*(.5*abs(UNITY_MATRIX_P[1][1])); if (any(p<0)||any(p>1)) { see+=.5; continue; } see+=smoothstep(-own*1.5,-own,SceneDepth(p)+vp.z); }
  see/=24; float E=_Eye*sends*_Now.x*see*exp(-_Now.w*d)/max(d*d,.25); if (E<=1e-9) return o; E*=Through(uv,d);
  E=E/(1+E*.35);      // right in front of it: the eye closes up
  float V=E*_Now.y*_Veil, most=min(sqrt(V*.00035/.0012),.10), size=max(most,px*5);
  float2 q=float2((id==1||id==2||id==4)?1:-1,(id==2||id==4||id==5)?1:-1)*size; c.xy+=q*float2(UNITY_MATRIX_P[0][0],UNITY_MATRIX_P[1][1])*(-vp.z)*1; c.z=c.w*.5; o.pos=c; o.q=q; o.k=float4(E,most,saturate(1.4-_Size.x/d/px*.5),px); return o; }
 float Hash(float n) { return frac(sin(n*127.1+_Seed*311.7)*43758.5453); }
 float4 frag(v2f i):SV_Target {
  float r=length(i.q), px=i.k.w, s=px*.85, E=i.k.x*_Now.y;
  float3 hot=lerp(_Colour.rgb,1,.25); float x=E*.016/(s*s), night=saturate((.9-_Now.y)/.45);      // to an eye used to the dark a far lamp is a clear point long after its light has become too little to count; by day it is lost sooner
  float point_=min(pow(max(x,1e-9),lerp(1,.5,night)),7)*exp(-r*r/(2*s*s))*i.k.z;
  // the veil, with the faint uneven rays every eye and lens has; never the same for two lamps, never strong enough to be a star
  float turn=atan2(i.q.y,i.q.x)*7.6394+24, f=frac(turn), ray=lerp(Hash(floor(turn)%48),Hash((floor(turn)+1)%48),f*f*(3-2*f)); float in_=saturate(1-r/max(i.k.y,1e-5));
  float veil=E*_Veil*.00035/(r*r+px*px*9+1.2e-5)*in_*in_*lerp(1,.86+.28*ray,smoothstep(.006,.03,r));
  float3 L=hot*point_+_Colour.rgb*veil; L=Tame(L,6); float grain=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))-.5; return float4(max(L+grain*.0006*min(veil,1),0),0); }
 ENDCG } } }
