// A gun's smoke: cards with the simulated puffs, lit from six sides in the baking, the light turned with the card. One draw call for each gun.
Shader "HeliKit/GunSmoke" {
 SubShader { Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 struct Puff { float3 p; float r; float3 s; float a; float f, roll, kind, hot; float3 d; float more; };      // d: the way it was blown, along the picture's width
 StructuredBuffer<Puff> _Puffs;
 sampler2D _A0,_B0,_A1,_B1; float3 _Tint; float _Grain; float4 _Fire, _FireC;     // where the flash is, how bright; its colour
 struct v2f { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float4 more:TEXCOORD1; /* mix of frames, amount, distance, radius */
  nointerpolation float3 ls:A0; nointerpolation float3 lu:A1; nointerpolation float4 lf:A2; nointerpolation float3 k:A3; float3 ray:TEXCOORD2; };
 v2f vert(uint vid:SV_VertexID, uint iid:SV_InstanceID) { v2f o; UNITY_INITIALIZE_OUTPUT(v2f,o); Puff q=_Puffs[iid]; static const float2 cs[6]={{-1,-1},{-1,1},{1,1},{-1,-1},{1,1},{1,-1}}; float2 c=cs[vid];
  float3 e=q.p-_WorldSpaceCameraPos; float d=length(e); float3 z=e/max(d,1e-4), x=normalize(cross(abs(z.y)<.999?float3(0,1,0):float3(0,0,1),z)), y=cross(z,x); float sn,co, dx=dot(q.d,x), dy=dot(q.d,y); sincos(q.roll+(dx*dx+dy*dy>1e-4?atan2(dy,dx):0),sn,co); float3 tx=x*co+y*sn, ty=y*co-x*sn;
  uint kind=(uint)q.kind; float flip=(kind&1)?-1:1;
  float3 w=(tx*c.x+ty*c.y)*q.r; float3 s=q.s-z*dot(q.s,z); float sl=length(s); if (sl>1e-4) w+=s*dot(w,s)/(sl*q.r);      // the air has pulled it long
  float amount=q.a*q.r/(q.r+sl)*smoothstep(.25,.9+.9*q.r,d); float2 uv=float2(c.x,c.y*flip)*.5+.5; float f=clamp(q.f,0,62.999); uint a=(uint)f, b=a+1;
  o.uv=float4((a&7)+uv.x,7-(a>>3)+uv.y,(b&7)+uv.x,7-(b>>3)+uv.y)/8; o.more=float4(f-a,amount,d,q.r);
  o.ls=float3(dot(_ToSun,tx),dot(_ToSun,ty)*flip,-dot(_ToSun,z)); o.lu=float3(tx.y,ty.y*flip,-z.y); float3 h=_Fire.xyz-q.p; float hh=dot(h,h); h/=sqrt(hh+1e-4); o.lf=float4(dot(h,tx),dot(h,ty)*flip,-dot(h,z),_Fire.w/(hh+.12)); o.k=float3(q.hot,kind>>1,iid);
  o.ray=e+w; o.pos=mul(UNITY_MATRIX_VP,float4(q.p+w,1)); if (amount<.002) o.pos=float4(0,0,-1,1); return o; }
 float Six(float3 l, float3 A, float3 B) { float3 q=l*l; return dot(q,float3(l.x>0?A.x:B.x,l.y>0?A.y:B.y,l.z>0?A.z:B.z)); }
 float4 frag(v2f i):SV_Target { float4 a,b;
  [branch] if (i.k.y<.5) { a=lerp(tex2D(_A0,i.uv.xy),tex2D(_A0,i.uv.zw),i.more.x); b=lerp(tex2D(_B0,i.uv.xy),tex2D(_B0,i.uv.zw),i.more.x); } else { a=lerp(tex2D(_A1,i.uv.xy),tex2D(_A1,i.uv.zw),i.more.x); b=lerp(tex2D(_B1,i.uv.xy),tex2D(_B1,i.uv.zw),i.more.x); }
  float3 rd=normalize(i.ray); float2 uv=ScreenAt(rd); float d=length(i.ray), back=SceneDepth(uv)/dot(rd,_CamFwd);
  float soft=saturate((back-d+.3*i.more.w)/(.9*i.more.w)); float o=saturate(a.a*1.012-.012)*i.more.y*soft*soft*(3-2*soft); 
  // The game's picture has steps of about a hundredth at any brightness, and a layer thinner than one of them would eat a whole one: thin layers are drawn in some pixels only, but there thicker.
  float thin=.015; if (o<thin) { float2 at=i.pos.xy+float2(5.588238,3.1127)*(_Grain+i.k.z*7); if (frac(52.9829189*frac(dot(at,float2(.06711056,.00583715))))*thin>=o) discard; o=thin; }
  float all=(a.x+a.y+a.z+b.x+b.y+b.z)/6; float c=dot(rd,_ToSun), g=.6, ph=lerp(1,min((1-g*g)/pow(1+g*g-2*g*c,1.5),4),.25+.25*(1-a.a));      // a thin rim glows against the sun
  float3 E=_Sun*.85*ph*Six(i.ls,a.rgb,b.rgb)+_Sky*(.32*Six(i.lu,a.rgb,b.rgb)+.18*all)+_Ground*(.35*Six(-i.lu,a.rgb,b.rgb)+.15*all)+_FireC.rgb*i.lf.w*(.6*Six(i.lf.xyz,a.rgb,b.rgb)+.4*all);
  float3 L=E*_Tint*o+float3(1,.36,.09)*b.a*i.k.x*o; float clear=exp(-_HazeDensity*i.more.z); return float4(lerp(_Haze*o,L,clear),o)*Through(uv,i.more.z); }
 ENDCG } } }
