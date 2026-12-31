// The lamps themselves while they are lit. A reflector is followed ray by ray: the filament and its picture in the bowl, broken up by the ribs of the front glass, so it changes as one walks round it and
// fills with light only from ahead. Position lights and beacons: the bulb inside coloured glass. Drawn over the model's own dark glass.
Shader "HeliKit/LampGlass" {
 Properties { _Kind ("0 reflector, 1 bulb in glass, 2 glowing sheet", Float) = 0  _Size ("Reflector: radius, depth. Glass: half its size", Vector) = (.085,.05,.0,0) }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back Offset -1,-1
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 #include "LampCommon.cginc"
 float _Kind; float4 _Size;
 struct v2f { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 e:TEXCOORD1; float3 n:TEXCOORD2; float far:TEXCOORD3; };
 v2f vert(appdata_base v) { v2f o; float3 w=mul(unity_ObjectToWorld,float4(v.vertex.xyz,1)).xyz; o.pos=mul(UNITY_MATRIX_VP,float4(w,1)); o.p=v.vertex.xyz; o.e=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz; o.n=v.normal; o.far=distance(w,_WorldSpaceCameraPos); return o; }
 // Nearest distance between a ray and the filament, a short upright wire (half length h) through c.
 float Wire(float3 p, float3 d, float3 c, float3 along, float h) { float3 q=p-c; float b=dot(d,along), den=max(1-b*b,1e-4), s=clamp((dot(q,along)-b*dot(q,d))/den,-h,h); float3 r=c+along*s-p; float t=max(dot(r,d),0); return length(r-d*t); }
 float4 frag(v2f i):SV_Target {
  float3 v=normalize(i.p-i.e), n=normalize(i.n); float3 L=0; float a=1;
  [branch] if (_Kind<.5) {      // reflector
   float R=_Size.x, D=_Size.y, r=length(i.p.xy)/R; float3 d=v; float px=max(length(fwidth(i.p.xy)),1e-5);
   // the front glass: upright ribs with a few cross ones, bending the rays a little
   float rib=.0062, keep=saturate(1.5-px/rib*2); d.x+=sin(i.p.x*6.2832/rib)*.075*keep; d.y+=sin(i.p.y*6.2832/.019+1.3)*.03*keep; d=normalize(d);
   float3 at=float3(i.p.xy,0), wire=float3(0,0,R*R/(4*D)-D); if (wire.z>-.006) wire.z=-.006; float s=.0045+px*.6;
   float own=exp(-pow(Wire(at,d,wire,float3(0,1,0),.011)/s,2));
   // the bowl z = -D(1-r2/R2)
   float k=D/(R*R), A=k*dot(d.xy,d.xy), B=2*k*dot(at.xy,d.xy)-d.z, C=k*dot(at.xy,at.xy)-D-at.z, disc=max(B*B-4*A*C,0), t=A>1e-6?(-B-sqrt(disc))/(2*A):-C/B; if (t<=0) t=A>1e-6?(-B+sqrt(disc))/(2*A):0;
   float3 h=at+d*t; float inside=smoothstep(1.02,.97,length(h.xy)/R)*step(0,t); float3 m=normalize(float3(-2*k*h.xy,1)), q=reflect(d,m);
   float w=Wire(h,q,wire,float3(0,1,0),.011), image=exp(-pow(w/(s*1.7),2))+.035*exp(-w/.012)+.004; float dull=.05*exp(-2.2*length(h.xy)/R);
   float face=saturate(-dot(v,float3(0,0,1))), rim=smoothstep(1,.93,r);
   L=_Colour.rgb*(own*40+image*inside*22+dull*1.2)*rim; L+=_Colour.rgb*.05*face*rim*pow(saturate(1-r),.5);      // dust on the glass
   L*=lerp(.35,1,face); a=rim*saturate(.35+.65*saturate(dot(L,.4)));
  } else if (_Kind<1.5) {      // a bulb in coloured glass
   float3 S=max(_Size.xyz,1e-4); float small=min(S.x,min(S.y,S.z)), c=saturate(dot(n,-v)); float d=Wire(i.p,v,0,float3(0,1,0),small*.35)/small;
   float sector=Sends(dot(-v,float3(0,0,1))); float3 hot=lerp(_Colour.rgb,1,.30), deep=_Colour.rgb*_Colour.rgb;
   L=hot*(14*exp(-d*d*9))+_Colour.rgb*(1.5*exp(-d*2.2))+deep*(.45*(.35+.65*c)); L*=lerp(.5,1,sector)*(.3+.7*c); a=.8;
  } else { L=_Colour.rgb*(.75+.25*saturate(dot(n,-v))); a=saturate(_Now.x)*.6; }      // a glowing sheet: even, without a lamp in it
  float show=_Kind<1.5?saturate(_Size.x/(i.far*_PixelAngle)*.5-.4):1; L*=show; a*=show;      // a pixel or two wide it would twinkle: there the point of the glare takes over, by as much as this goes
  L=Tame(L,30*pow(saturate(_Now.y),1.4))*(_Now.x*_Now.y)*exp(-_Now.w*i.far); a*=saturate(_Now.x*4); return float4(L,a)*Through(ScreenAt(mul((float3x3)unity_ObjectToWorld,v)),i.far); }
 ENDCG } } }
