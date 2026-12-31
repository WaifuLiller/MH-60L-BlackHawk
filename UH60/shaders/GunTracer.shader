// Burning rounds in flight, what bounces off the ground, and the light on ground and dust where they hit. All in one draw call.
// The brightness is that of one small very bright spot, spread over the way it went during the exposure and over the width it is drawn with. Then every colour saturates by
// itself, as in a camera: fast rounds become red streaks with a pale core, slow ones white-hot points with a red rim, dying ones dark red. Nothing of that is painted.
Shader "HeliKit/GunTracer" {
 SubShader { Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 struct Item { float3 a; float wide; float3 b; float kind; float4 l; float4 n; };
 // streak: a, b its ends now; wide: half width of the flame; l.xy: its light at either end, z: share of the exposure it burned
 // glow:   a the place, n.xyz the surface; wide, l.y: half width and height of the dust; l.x: light in the dust, l.z: on the ground, l.w: how far that reaches
 StructuredBuffer<Item> _Items;
 float4 _ByDay;                          // by day: light of the flame, the most of it one place of a streak can have, the most a pixel can show, half width in pixels of the thinnest
 float4 _Look; float _Hold, _Day;      // most a pixel can show, brightness, thinnest line in thousandths of the picture's height, light of the dust; most light one place of a streak or point can have
 struct v2f { float4 pos:SV_POSITION; float4 u:TEXCOORD0; float3 w:TEXCOORD1; nointerpolation uint k:TEXCOORD2; float far:TEXCOORD3; };
 static const int Parts=4; static const float Out=5;
 v2f vert(uint id:SV_VertexID, uint k:SV_InstanceID) {
  v2f o=(v2f)0; Item i=_Items[k]; o.k=k; uint c=id%6, part=id/6; float x=(c==1||c==2||c==4)?1:0, y=(c==2||c==4||c==5)?1:-1;
  // 2 triangles: (0,-)(1,-)(1,+) and (0,-)(1,+)(0,+)
  if (c==3) { x=0; y=-1; }
  float3 cam=_WorldSpaceCameraPos;
  if (i.kind>.5) { if (part>0) { o.pos=float4(0,0,-1,1); return o; }
   float3 e=i.a-cam; float d=length(e), r=max(i.l.w,i.wide*2.6); r=max(r,4*_PixelAngle*d); float3 v=e/max(d,1e-3), s=normalize(cross(abs(v.y)>.99?float3(1,0,0):float3(0,1,0),v)), t=cross(v,s);
   // The card stands in front of all of it; when the eye is inside, right before the eye.
   float at=max(d-r,.4), big=d>r*1.05?r*at/sqrt(max(d*d-r*r,1e-4))*1.02:at*4; float3 p=cam+v*at+(s*(x*2-1)+t*y)*big; o.w=p; o.far=d; o.pos=mul(UNITY_MATRIX_VP,float4(p,1)); return o; }
  float3 d=i.b-i.a, p=i.a+d*((part+x)/Parts), e=p-cam; float far=length(e); float3 v=e/max(far,1e-3), across=cross(d,v); float side=length(across); float3 right=side>1e-3?across/side:normalize(cross(v,UNITY_MATRIX_V[1].xyz)), up=cross(v,right);
  if (dot(up,d)<0) up=-up;
  float w=lerp(max(i.wide,max(.8*_PixelAngle,_Look.z*2e-3/abs(UNITY_MATRIX_P[1][1]))*far),max(i.wide,_ByDay.w*_PixelAngle*far),_Day), tip=lerp(1.6,2.4,_Day), end=(part+x)==0?-1:(part+x)==Parts?1:0;
  // Drawn wider than it is, it ought to get as much dimmer. Only by the root of that: true to the light it would be lost in the pixels from 1 km on, and the eye does see it there.
  // side: the way it went, as seen from here. Seen from behind it is short, and bright.
  float light=lerp(i.l.x,i.l.y,(part+x)/Parts)*i.l.z*_Look.y*sqrt(i.wide/w)*(2*i.wide/(side+2*w)); light/=1+light/_Hold;
  // By day nothing is helped: a spot drawn twice as wide as it is has a quarter of the light. So it is a bright red point near by, a faint one far out, and drowns in the sunlight before it burns out; what bounces is lost sooner.
  float back=(part+x)/Parts, sun=lerp(i.l.x,i.l.y,back)*i.l.z*_ByDay.x*(i.wide/w)*(2*i.wide/(side+2*w)); sun/=1+sun/_ByDay.y; sun*=lerp(1,lerp(.5,1,back),smoothstep(1,6,side/w));
  // Seen from behind there is no tail: both ends lie on one spot, which must be one round point.
  p+=right*y*w*Out+up*end*w*tip; o.u=float4(y*w*Out,w,end*tip*w,light); o.w=float3(sun,0,0); o.far=far; o.pos=mul(UNITY_MATRIX_VP,float4(p,1)); return o; }
 float3 Sees(float3 c) { return _Look.x*(1-exp(-c/_Look.x)); }
 float Erf(float x) { float a=abs(x), t=1/(1+.47047*a); return sign(x)*(1-t*(.3480242+t*(-.0958798+t*.7478556))*exp(-a*a)); }
 // The flame is bright and thick with smoke: against a bright sky it must stay red, not turn the sky white.
 float4 Over(float3 c, float fade) { return float4(c,.9*(1-exp(-.7*c.r)))*fade; }
 float H(float3 p) { p=frac(p*.3183099+.1); p*=17; return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
 float Noise(float3 x) { float3 i=floor(x), f=x-i; f=f*f*(3-2*f); return lerp(lerp(lerp(H(i),H(i+float3(1,0,0)),f.x),lerp(H(i+float3(0,1,0)),H(i+float3(1,1,0)),f.x),f.y),lerp(lerp(H(i+float3(0,0,1)),H(i+float3(1,0,1)),f.x),lerp(H(i+float3(0,1,1)),H(i+1),f.x),f.y),f.z); }
 float4 frag(v2f i):SV_Target { Item g=_Items[i.k]; float2 uv=i.pos.xy/_ScreenParams.xy; float fade=exp(-_HazeDensity*i.far)*Through(uv,i.far);
  if (g.kind<.5) {
   // A streak's ends are cut off nearly square; a point is as long as it is wide, and round.
   float w=i.u.y, y=i.u.x/w, z=i.u.z/w, over=max(abs(z)-.2,0), q=y*y+over*over*2.2;
   float hot=exp(-q*1.5), red=exp(-q*.45), halo=.012/(1+q*.6)*saturate(1.25-abs(y)*.25)*saturate(1.6-over*1.2);
   float3 dusk=float3(1,.50,.48)*hot*.8+float3(1,.018,.05)*(red+halo);
   // By day too each colour saturates by itself, from the real red of the flame (607 nm): the middle runs pale only where it is close.
   float3 sunlit=_ByDay.z*(1-exp(-float3(1,.12,.085)*(exp(-q*1.1)*saturate((4.84-q)*2)*i.w.x)/_ByDay.z));
   float4 o=Over(lerp(Sees(dusk*i.u.w),sunlit,_Day),fade); o.a=lerp(o.a,(1-exp(-1.0*sunlit.r))*fade,_Day); return o;     // by day it hides the bright sky behind it, or that would wash it out to white
  }
  float3 cam=_WorldSpaceCameraPos, rd=normalize(i.w-cam); float deep=SceneDepth(uv)/max(dot(rd,_CamFwd),1e-3); float3 n=g.n.xyz, o=cam-g.a;
  float grow=max(1,2*_PixelAngle*i.far/g.wide), a=g.wide*grow, b=max(g.l.y,1.2*_PixelAngle*i.far);
  float on=dot(o,n), dn=dot(rd,n); float3 O=(o-n*on)/a+n*(on-.25*b)/b, D=(rd-n*dn)/a+n*dn/b; float dd=dot(D,D), root=sqrt(dd), m=dot(O,D)/root, off=max(dot(O,O)-m*m,0);
  // Thrown up in tufts, and lit from the middle.
  float dust=0; [branch] if (g.l.x>0 && off<7) { float3 mid=o+rd*clamp(-m/root,0,deep), t=mid*(2.2/a)+g.n.w; float tuft=Noise(t*float3(1,.8,1))*.6+Noise(t*2.7+5)*.3+Noise(t*6.1+9)*.15; off=max(off+(1-tuft*1.7)*.9,0);
  dust=exp(-off)*saturate(tuft*2-.35)*.55/(.25+off)*.8862/root*(Erf(root*deep+m)-Erf(m)); }
  float3 at=o+rd*deep; float h=.7, r2=dot(at,at), reach=saturate(1-r2/(g.l.w*g.l.w)); float up=dot(at,n); float ground=reach*reach*(h*h)/(dot(at-n*h,at-n*h))*saturate(.25+.75*h/sqrt(r2+h*h))*saturate(1.5-abs(up)*.3);
  return float4(Sees((lerp(float3(1,.022,.045),float3(.6,.17,.05),_Day)*dust*g.l.x/sqrt(grow*b/g.l.y)+lerp(float3(1,.03,.035),float3(.6,.17,.05),_Day)*ground*g.l.z)*_Look.w)*fade,0); }
 ENDCG } } }
