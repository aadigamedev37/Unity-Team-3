Shader "StealMan/SpectralRim" {
Properties { [HDR] _Color("Energy", Color)=(0,2,3,1) }
SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
Pass { Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float3 normalWS:TEXCOORD1;};
CBUFFER_START(UnityPerMaterial)
half4 _Color;
CBUFFER_END
V vert(A a){V o;o.positionWS=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(a.normalOS);return o;}
half4 frag(V i):SV_Target {half rim=pow(1-saturate(dot(normalize(i.normalWS),GetWorldSpaceNormalizeViewDir(i.positionWS))),2);half scan=.92+.08*sin(i.positionWS.y*32-_Time.y*4);return half4(_Color.rgb*(.06+rim)*scan,.18+rim*.72);}
ENDHLSL
} }
}