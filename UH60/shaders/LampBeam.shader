// Light a lamp throws into misty air, summed along the line of sight. Seen from the lamp the line sweeps through an angle, and in steps of that angle the falling off with the square of the distance is exact:
// few steps, no bands, no noise, the same from the side, from inside and through the cockpit glass. In clear air almost nothing is left, as in life. It ends where something stands, and nowhere else.
Shader "HeliKit/LampBeam" {
 Properties { _Reach ("m", Float) = 200 }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass { Blend One One ZWrite Off ZTest Always Cull Front
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 #include "FxCommon.cginc"
 #include "LampCommon.cginc"
 float _Reach, _Power;
 struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; };
 v2f vert(float4 v:POSITION) { v2f o; o.w=mul(unity_ObjectToWorld,float4(v.xyz,1)).xyz; o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1)); return o; }
 float4 frag(v2f i):SV_Target {
  float3 e=_WorldSpaceCameraPos, rd=normalize(i.w-e), z=normalize(unity_ObjectToWorld._m02_m12_m22), lamp=unity_ObjectToWorld._m03_m13_m23; float2 uv=ScreenAt(rd);
  float end=min(SceneDepth(uv)/max(dot(rd,_CamFwd),1e-3),_Reach*3); float back=_Reflector?_Shape.w:0; float3 o=e-(lamp-z*back);      // from where its rays seem to meet
  float mid=-dot(o,rd); float3 foot=o+rd*mid; float h=max(length(foot),.03); float3 u=foot/h;
  // t = mid + h tan(f): the part of the line in front of the lens and nearer than what stands there
  float from=0, till=end;
  if (_Reflector) { float a=dot(o,z)-back, b=dot(rd,z); if (abs(b)>1e-5) { float t=-a/b; if (b>0) from=max(from,t); else till=min(till,t); } else if (a<0) return 0; }
  // nothing beyond its reach
  float past=_Reach*_Reach-h*h; if (past<=0) return 0; past=sqrt(past); from=max(from,mid-past); till=min(till,mid+past);
  if (till<=from) return 0; float A=atan((from-mid)/h), B=atan((till-mid)/h);
  float R=length(float2(dot(z,u),dot(z,rd))), f0=atan2(dot(z,rd),dot(z,u));      // cosine to the lamp's axis = R cos(f-f0)
  if (_Reflector) { float least=1/sqrt(1+_Shape.y*_Shape.y*6.5), k=least/max(R,1e-4); if (k>=1) return 0; float w=acos(k); A=max(A,f0-w); B=min(B,f0+w); if (B<=A) return 0; }
  int N=_Reflector?14:7; float step_=(B-A)/N, sum=0;
  [loop] for (int n=0;n<N;n++) { float f=A+(n+.5)*step_, s,c; sincos(f,s,c); float t=mid+h*s/c, d=h/c, fwd=-s, g=.6, P=.35+.65*(1-g*g)*pow(max(1+g*g-2*g*fwd,.02),-1.5)*.45;      // drops throw light mostly onward: fwd is 1 looking into the lamp
   float far=saturate(1-pow(d/_Reach,2)); sum+=far*far*Sends(R*cos(f-f0))*P*exp(-_Now.w*(t+d)); }
  float L=_Power*_Now.x*_Now.z*sum*step_/h*.0796*12;      // three times what one scattering gives: in mist light is thrown on many times, and the eye sees a beam against the dark better than a screen shows it
   L=L/(1+L*_Now.y*.55); float grain=frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))-.5;
  return float4(max(_Colour.rgb*L*(1+grain*.012),0)*_Now.y*Through(uv,min(max(mid,0),end)),0); }
 ENDCG } } }
