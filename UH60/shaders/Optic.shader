// The front camera's optics: mirror pieces (kind 0), lenses (1), clear panes (2), the green coated pane (3) and the main lens's front element (4). What they mirror is worked out for every
// pixel from the way it is really thrown back: brightness and colour from the game's own reflection picture, which is too smooth to be seen in a mirror as small as this, and in it clouds, hills,
// fields, the sun and the helicopter's own dark nose above. All light comes from the game's sun, sky and fog, so dusk, cloud and night need nothing of their own.
Shader "HeliKit/Optic" {
 Properties {
  _Kind ("Kind", Float) = 0
  _MainTex ("Colour", 2D) = "white" {}  _BumpMap ("Normal", 2D) = "bump" {}  _MetallicGlossMap ("R metal G open B dust A smooth", 2D) = "white" {}
  _Coat ("Coating, seen straight on", Vector) = (.4,.46,.8,0)  _Edge ("Coating, seen from the side", Vector) = (.5,.42,.66,0)  _Body ("Own colour, how solid", Vector) = (.01,.012,.03,.1)
  _Hull ("Nose above: height, front end, half width, m", Vector) = (.3,.35,.9,0)  _Curve ("Steepest slope of a lens", Float) = .55
  [HideInInspector] _Src ("", Float) = 1  [HideInInspector] _Dst ("", Float) = 0  [HideInInspector] _Depth ("", Float) = 1
 }
 SubShader { Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
 Pass { Blend [_Src] [_Dst] ZWrite [_Depth] ZTest LEqual Cull Back
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fragment _ FOG_LINEAR FOG_EXP FOG_EXP2
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 sampler2D _MainTex, _BumpMap, _MetallicGlossMap; float4 _Coat, _Edge, _Body, _Hull, _MainLightPosition, _MainLightColor, _ScaledScreenParams; float _Kind, _Curve;
 float4x4 _ToHead;      // from the mesh's own frame to the camera head's: x right, y up, z ahead, 0 in its middle
 float4x4 _ToNose;      // from the head's frame, which turns, to the same place looking straight ahead: what hangs above does not turn with it
 struct v2f { float4 pos:SV_POSITION; float2 u:TEXCOORD0; float3 w:TEXCOORD1; float3 n:TEXCOORD2; float4 t:TEXCOORD3; float3 h:TEXCOORD4; };
 v2f vert(appdata_tan v) { v2f o; o.w=mul(unity_ObjectToWorld,float4(v.vertex.xyz,1)).xyz; o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1)); o.u=v.texcoord.xy; o.n=UnityObjectToWorldNormal(v.normal);
  o.t=float4(UnityObjectToWorldDir(v.tangent.xyz),v.tangent.w*unity_WorldTransformParams.w); o.h=mul(_ToHead,float4(v.vertex.xyz,1)).xyz; return o; }

 float3 Head(float3 d) { return mul((float3x3)_ToHead,mul((float3x3)unity_WorldToObject,d)); }
 float Lum(float3 c) { return dot(c,float3(.25,.6,.15)); }
 float Hash(float2 p) { p=frac(p*float2(.1031,.1030)); p+=dot(p,p.yx+33.33); return frac((p.x+p.y)*p.y); }
 float Noise(float2 p) { float2 i=floor(p), f=p-i; f=f*f*(3-2*f); i+=512; return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y); }
 // Every layer goes as soon as it is finer than a pixel (or than the surface is smooth): nothing may glitter.
 float Layers(float2 p, float wide) { float s=0, a=.5, z=1; for (int k=0;k<5;k++) { s+=a*lerp(.5,Noise(p),saturate(1.6-1.6*wide*z)); a*=.5; z*=2.1; p=float2(p.x*1.68-p.y*1.26,p.x*1.26+p.y*1.68)+7.3; } return s/.96875; }
 float3 Probe(float3 d, float lod) { return DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,d,lod),unity_SpecCube0_HDR); }

 // What lies that way: r in the world, h and rh place and way in the head's frame, blur how far one pixel or a dull surface spreads it, radians.
 float3 Around(float3 r, float3 h, float3 rh, float blur, float open) {
  float2 flat_=normalize(r.xz+1e-5); float3 S=_MainLightPosition.xyz, sun=_MainLightColor.rgb;
  float3 rim=Probe(normalize(float3(flat_.x,.05,flat_.y)),3), sky=Probe(normalize(float3(r.x,max(r.y,.03),r.z)),1+blur*12), low=Probe(normalize(float3(r.x,min(r.y,-.3),r.z)),3);
  float grey=Lum(rim), high=saturate(S.y*3+.1);
  // sky: brighter clouds, hanging flat, so they lie closer together towards the horizon
  float up=max(r.y,0), k=1/(up+.16); float2 q=r.xz*k*1.6; float c=Layers(q+3.1,blur*k*k*.6), cloud=smoothstep(.50,.70,c), thick=smoothstep(.55,.8,c);
  float3 white=lerp(rim,grey.xxx,.75)*1.1+sun*(.16*high)*(1-.55*thick);
  sky=lerp(sky*.8,white,cloud*(.35+.65*smoothstep(0,.16,up)));
  float near_=saturate(dot(r,S)); sky+=sun*(.35*pow(near_,60)+.07*pow(near_,7));
  // ground: hazy far off, darker near, with woods and fields in it
  float down=max(-r.y,0), g=1/(down+.07); float2 p=r.xz*g*2; float field=Layers(p*1.6+11,blur*g*g*.3), wood=smoothstep(.44,.54,Layers(p*.8+29,blur*g*g*.15));
  float3 land=lerp(low*(.9+1.5*smoothstep(.3,.7,field))+grey*.05,low*.32,wood); land=lerp(land,rim*.85,exp(-down*9)*.7);
  // a line of hills
  float ridge=.012+.05*Noise(flat_*3.1+5)+.022*Noise(flat_*9.7+2), w=.004+blur; float3 hill=lerp(low*.5,rim*.6,.35); 
  float3 L=lerp(lerp(land,hill,smoothstep(-.012-w,-.004+w,r.y)),sky,smoothstep(ridge-w,ridge+w,r.y));
  // the sun itself, small and sharp
  float s2=max(2e-5,blur*blur*.7+2e-5), away=2*(1-dot(r,S)); L+=sun*(min(26,.006/s2)*exp(-away/s2))*open*smoothstep(-.02,.02,S.y);
  // the helicopter's nose above: flat dark paint, a little lighter towards its front end, where the ground lights it
  h=mul(_ToNose,float4(h,1)).xyz; rh=mul((float3x3)_ToNose,rh);
  if (rh.y>.01) { float t=(_Hull.x-h.y)/rh.y; float2 a=float2(h.x+rh.x*t,h.z+rh.z*t); float2 e=float2(abs(a.x)-(_Hull.z-.3),a.y-(_Hull.y-.3)); float dist=length(max(e,0))+min(max(e.x,e.y),0)-.3, soft=.012+t*blur*1.5;
   float3 paint=(low*.06+ShadeSH9(half4(0,-1,0,1))*.045)*(1+1.2*exp(min(dist,0)*9)); L=lerp(L,paint,smoothstep(soft,-soft,dist)*smoothstep(.02,.1,rh.y)); }
  return max(L,0); }

 // Bright things keep little of the coating's colour, dull ones all of it: so a cloud or the sun in the blue mirror is white, and the rest navy (as in photo 8557911).
 float3 Tinted(float3 L, float3 tint, float3 ref) { return L*lerp(tint,1,smoothstep(.75,2.2,Lum(L)/max(Lum(ref),1e-6))*.8); }
 float3 Fog(float3 L, float a, float3 w, float2 at) { float f=1, d=distance(w,_WorldSpaceCameraPos);
  #if defined(FOG_EXP)
  f=exp2(-unity_FogParams.y*d);
  #elif defined(FOG_EXP2)
  f=unity_FogParams.x*d; f=exp2(-f*f);
  #elif defined(FOG_LINEAR)
  f=d*unity_FogParams.z+unity_FogParams.w;
  #endif
  return L*saturate(f)+unity_FogColor.rgb*(a*(1-saturate(f))); }
 // The game's own see-through things fade in its clouds like this; solid ones lie under them.
 float Cloud(float4 pos, float d) { if (_VC_RenderedCloudEnabled<.5) return 1; float2 s=pos.xy; if (_ProjectionParams.x<0) s.y=_ScaledScreenParams.y-s.y; s/=_ScaledScreenParams.xy;
  float z=(pow(saturate(d/max(_VC_MaxDistance,1)),_VC_CloudDepthParams.w)*(_VC_CloudDepthParams.x-1)+.5)*_VC_CloudDepthParams.y; return exp(-max(tex3Dlod(_VC_CloudDepthTexture,float4(s.x,1-s.y,z,0)).r,0)); }

 float4 frag(v2f i):SV_Target {
  float3 N=normalize(i.n), e=normalize(_WorldSpaceCameraPos-i.w), h=i.h, up=normalize(mul((float3x3)unity_ObjectToWorld,float3(0,1,0))), S=_MainLightPosition.xyz, sun=_MainLightColor.rgb;
  float4 mr=tex2D(_MetallicGlossMap,i.u); float3 col=tex2D(_MainTex,i.u).rgb, n=N; int kind=(int)(_Kind+.5);
  if (kind<2) { float3 T=normalize(i.t.xyz-N*dot(i.t.xyz,N)+1e-6), b; b.xy=tex2D(_BumpMap,i.u).rg*2-1; b.z=sqrt(saturate(1-dot(b.xy,b.xy))); n=normalize(T*b.x+cross(N,T)*i.t.w*b.y+N*b.z); }
  float c=saturate(dot(n,e)), edge=pow(1-c,5); float3 r=reflect(-e,n), rh=Head(r); float px=max(length(fwidth(r)),1e-5);
  float3 amb=max(ShadeSH9(half4(n,1)),0), ref=Probe(float3(0,1,0),6)*.5+Probe(normalize(float3(r.x,.05,r.z)),5)*.5, L; float a=1, lit=saturate(dot(n,S)); float2 at=h.xy*1000;      // mm

  [branch] if (kind==0) {      // mirror piece
   float dull=1-mr.a, blur=max(px,dull*dull*.6); float3 tint=lerp(_Coat.rgb,_Edge.rgb,smoothstep(.95,.45,c));
   float3 m=Tinted(Around(r,h,rh,blur,mr.g),tint,ref); m=lerp(m,Around(r,h,rh,max(px,.25),0),edge*.6);
   L=m*mr.g+_Body.rgb*(amb+sun*lit*.4)*mr.g;
   L=lerp(col*(amb*mr.g+sun*lit*mr.g*.8),L,mr.r)+mr.b*.045*(amb+sun*lit)*mr.g;      // thin painted lines; dust
  } else [branch] if (kind==1 || kind==4) {      // lens: several curved faces one behind the other, each with its own picture of the world, the hollow ones upside down
   float3 ax=normalize(mul(transpose((float3x3)_ToHead),float3(0,0,1))); ax=UnityObjectToWorldNormal(ax); float3 side=n-ax*dot(n,ax); float v=saturate(dot(ax,e)), rim=saturate(length(side)/_Curve); float3 look=e-ax*dot(e,ax);
   float3 violet=lerp(float3(.42,.22,1),float3(.75,.25,.75),smoothstep(.95,.5,c)), blue=lerp(float3(.12,.34,1),float3(.3,.2,.95),smoothstep(.95,.5,c)), warm=lerp(float3(.95,.5,.25),float3(.4,.75,.35),smoothstep(.95,.5,c));
   float3 n2=normalize(ax-side*.75-look*.10), n3=normalize(ax+side*.38+look*.22), r2=reflect(-e,n2), r3=reflect(-e,n3);
   float in2=smoothstep(1,.86,length(side/_Curve+look*.35)), in3=smoothstep(.74,.62,length(side/_Curve+look*.8));      // the deeper ones are smaller and slip behind the mount
   L=Around(r,h,rh,max(px,.004),mr.g)*(_Coat.rgb*violet*.24+edge*.6);
   L+=Around(r2,h,Head(r2),max(px,.02),mr.g)*blue*(.2*in2)+Around(r3,h,Head(r3),max(px,.03),mr.g)*warm*(.08*in3);
   if (kind==1) {      // down in the tube: rings of the mount, black in the middle
    float d=length(side/_Curve+look*1.3); float ring=smoothstep(.05,0,abs(d-.80))*.8+smoothstep(.035,0,abs(d-.58))*.5; float3 deep=lerp(float3(.010,.008,.030),float3(.003,.002,.006),smoothstep(.75,.3,d))+ring*float3(.045,.04,.06);
    L=(L+deep*(amb*1.6+sun*lit*.5))*mr.g; L*=lerp(1,.35,smoothstep(.86,1.05,rim)); }
   else { a=saturate(.16+edge*.5+.25*smoothstep(.8,1.05,rim)); L+=float3(.004,.003,.01)*amb; }
  } else {      // panes
   float grain=Layers(at*.09,length(fwidth(at))*.09), wipe=Layers(float2(at.x*.03+at.y*.012,at.y*.055-at.x*.022)+40,length(fwidth(at))*.06), smear=smoothstep(.45,.8,wipe)*.3+smoothstep(.5,.85,grain)*.3;
   float film=smoothstep(.95,.4,c); float3 tint=lerp(_Coat.rgb,_Edge.rgb,film), sharp=Around(r,h,rh,max(px,.004),mr.g), wide=Around(r,h,rh,.22,0);
   if (kind==3) {      // the coated one: throws back its green, strongest from what lies ahead, and lets next to nothing through
    float3 ax=normalize(N+(up*(at.y-40)*.0011)), r2=reflect(-e,ax);      // its hollow back face: a second, larger picture
    float3 m=lerp(Around(r2,h,Head(r2),max(px,.03),mr.g),wide,.45); L=Tinted(m,tint,ref*1.6)*.42+Tinted(sharp,tint,ref)*.12+sharp*(.035+.6*edge);
    L+=tint*(amb*.16+sun*lit*.10); a=lerp(.74,1,film); L+=smear*.02*(amb+sun*lit);
   } else { L=sharp*(tint*_Coat.w+.035+.75*edge)*(1-.35*smear)+wide*smear*.02; a=saturate(_Body.a+edge*.75+smear*.05); L+=_Body.rgb*amb+smear*(.010*amb+.022*sun*lit*(1+5*pow(saturate(dot(-e,S)),6))); }
  }
  L=3.2*(1-exp(-L/3.2)); L=Fog(L,a,i.w,i.pos.xy); if (kind<2) return float4(L,1);
  return float4(L,a)*Cloud(i.pos,distance(i.w,_WorldSpaceCameraPos)); }
 ENDCG } } }
