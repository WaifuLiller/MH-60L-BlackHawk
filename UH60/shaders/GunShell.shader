// Empty cases and links of a window gun, all of them in one draw call for the near shape and one for the far shape. Each piece comes as a stretch of its flight in closed form (Shells.cs), so
// the processor only touches a piece when something happens to it, and every camera and every frame rate sees the same.
Shader "HeliKit/GunShell" {
 SubShader { Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite On ZTest LEqual Cull Back
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 struct Corner { float3 p, n; float4 t; float2 u; float kind, pad; };
 // a: place and time it had there; b: speed that the air (or the ground) takes away, and how fast; c: speed that stays; flags 1 link, 2 turns with the way it still goes (rolling), 4 still in the gun
 // d: turn; e: turning, rad/s, and spin about its own long axis; f: time it is gone, chance 0..1, share of the sun it gets
 struct Item { float4 a, b, c, d, e, f; };
 StructuredBuffer<Corner> _Corners; StructuredBuffer<Item> _Items; int _First;
 float4 _Anchor, _Mouth, _MouthWay, _Fire, _FireC; float3 _CamVel; float _Now, _Exposure, _Fades;
 sampler2D _MainTex, _BumpMap, _MetallicGlossMap;
 struct v2f { float4 pos:SV_POSITION; float2 u:TEXCOORD0; float3 w:TEXCOORD1; float3 n:TEXCOORD2; float4 t:TEXCOORD3; float3 k:TEXCOORD4; nointerpolation float3 l:TEXCOORD5; };      // k: how solid, how far out of the horn, how small it is; l: chance, sun, distance
 float4 Mul(float4 a, float4 b) { return float4(a.w*b.xyz+b.w*a.xyz+cross(a.xyz,b.xyz),a.w*b.w-dot(a.xyz,b.xyz)); }
 float3 Turn(float4 q, float3 v) { float3 t=2*cross(q.xyz,v); return v+q.w*t+cross(q.xyz,t); }
 v2f vert(uint id:SV_VertexID, uint k:SV_InstanceID) {
  v2f o=(v2f)0; Item i=_Items[k+(uint)_First]; Corner c=_Corners[id]; uint flags=(uint)(i.c.w+.5); o.pos=float4(0,0,-1,1); if ((flags&1)!=(uint)(c.kind+.5)) return o;      // both shapes are in every draw: the other one's corners fall on one spot
  float age=max(_Now-i.a.w,0), e=exp(-i.b.w*age), way=(1-e)/max(i.b.w,1e-4), left=i.f.x-_Now; if (left<=0) return o;
  float3 mid=i.a.xyz+_Anchor.xyz+i.c.xyz*age+i.b.xyz*way, v=i.c.xyz+i.b.xyz*e;
  float fast=length(i.e.xyz), half_=.5*fast*((flags&2)?way:age), spin=.5*i.e.w*age; float4 q=Mul(float4(i.e.xyz*(sin(half_)/max(fast,1e-4)),cos(half_)),Mul(i.d,float4(0,0,sin(spin),cos(spin))));
  float3 eye=mid-_WorldSpaceCameraPos; float d=length(eye), pixel=_PixelAngle*d; eye/=max(d,1e-3);
  // Thinner than a pixel it would flicker: then it is drawn as wide as one, and as much fainter.
  float grow=max(1,pixel*1.1/.0115); float3 r=Turn(q,c.p)*grow, m=(v-_CamVel)*_Exposure; m-=eye*dot(m,eye); if (flags&4) m*=smoothstep(.045,.12,dot(mid-_Mouth.xyz,_MouthWay.xyz)); float l=length(m);      // drawn out only when clear of the horn, or it would cut the wall
  // Drawn out along the way it goes past the camera while the shutter is open.
  if (l>1e-5) r+=m*(.5*clamp(dot(r,m)/(l*.018*grow),-1,1));
  o.w=mid+r; o.n=Turn(q,c.n); o.t=float4(Turn(q,c.t.xyz),c.t.w); o.u=c.u; float size=.045*grow;
  o.k=float3(size/(size+max(l-.004,0))/(grow*grow)*saturate(left/_Fades),(flags&4)?dot(o.w-_Mouth.xyz,_MouthWay.xyz):1,saturate(pixel/.006)); o.l=float3(i.f.yz,d);
  o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1)); return o; }
 // What the metal mirrors: ground, the hazy horizon, the sky; the rougher, the more they run together.
 float3 Around(float3 r, float rough) { float3 rim=_Haze*min(1,1.5*dot(_Sky,.333)/max(dot(_Haze,.333),1e-5)); float w=.06+.7*rough; return lerp(lerp(_Ground,rim,smoothstep(-2*w,.02,r.y)),_Sky,smoothstep(0,.25+w,r.y)); }
 // As the game's own lit materials reckon a highlight.
 float Shine(float3 n, float3 l, float3 e, float rough) { float3 h=normalize(l+e); float nh=saturate(dot(n,h)), lh=saturate(dot(l,h)), r=max(rough*rough,.004), a=nh*nh*(r*r-1)+1.00001; return r*r/(a*a*max(.1,lh*lh)*(r*4+2)); }
 float4 frag(v2f i):SV_Target {
  float4 base=tex2D(_MainTex,i.u), mr=tex2D(_MetallicGlossMap,i.u); float3 b; b.xy=tex2D(_BumpMap,i.u).rg*2-1; b.xy*=1-.8*i.k.z; b.z=sqrt(saturate(1-dot(b.xy,b.xy)));
  float3 N=normalize(i.n), T=normalize(i.t.xyz-N*dot(i.t.xyz,N)+1e-6), n=normalize(T*b.x+cross(N,T)*i.t.w*b.y+N*b.z), e=normalize(_WorldSpaceCameraPos-i.w);
  // The smaller on the screen and the quicker the surface turns from pixel to pixel, the duller: else they glitter as white specks.
  float3 dx=ddx(n), dy=ddy(n); float rough=1-mr.a; rough=sqrt(saturate(rough*rough+min(.5,.5*(dot(dx,dx)+dot(dy,dy)))+.2*i.k.z));
  float metal=mr.r; float3 colour=base.rgb*(.82+.36*i.l.x), f0=lerp(.04,colour,metal), matt=colour*(1-metal)*.96;
  float inside=smoothstep(-.055,.012,i.k.y), sun=i.l.y*inside, up=.12+.88*inside;      // dark in the horn
  float edge=1-saturate(dot(n,e)); edge*=edge; edge*=edge; float3 L=(matt+f0*Shine(n,_ToSun,e,rough))*_Sun*(saturate(dot(n,_ToSun))*sun);
  L+=(matt*lerp(_Ground,_Sky,.5+.5*n.y)+Around(reflect(-e,n),rough)*lerp(f0,saturate(1-rough+metal),edge*.6)/(1+rough*rough*rough*rough))*up;
  float3 f=_Fire.xyz-i.w; float ff=dot(f,f); f/=sqrt(ff+1e-4); L+=_FireC.rgb*(_Fire.w/(ff+.12))*(colour*(.2+.6*saturate(dot(n,f)))+f0*(Shine(n,f,e,max(rough,.4))*saturate(dot(n,f))))*(.3+.7*inside);
  float most=lerp(2.2,1.1,i.k.z); L=most*(1-exp(-L/most)); float a=i.k.x;
  return float4(lerp(_Haze,L,exp(-_HazeDensity*i.l.z))*a,a)*Through(i.pos.xy/_ScreenParams.xy,i.l.z); }
 ENDCG } } }
