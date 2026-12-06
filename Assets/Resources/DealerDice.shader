Shader "CyberCasino/DiceSurface" { Properties {_Color("Color",Color)=(1,1,1,1)}
SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass { Tags {"LightMode"="UniversalForward"} ZWrite On Cull Back
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Color;
CBUFFER_END
struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
struct V {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float3 positionWS:TEXCOORD1;};
V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.positionWS=TransformObjectToWorld(a.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(a.normalOS);return o;}
half4 frag(V i):SV_Target {float3 n=normalize(i.normalWS),l=normalize(float3(.4,.9,-.6)),v=normalize(GetWorldSpaceViewDir(i.positionWS));float shade=.24+.76*saturate(dot(n,l));float spec=pow(saturate(dot(n,normalize(l+v))),48)*.18;return half4(_Color.rgb*shade+spec,1);}
ENDHLSL
}}
SubShader { Tags {"RenderType"="Opaque"}
 Pass { Tags { "LightMode"="ForwardBase" } ZWrite On Cull Back
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 fixed4 _Color;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;};
 struct v2f {float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;};
 v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
 fixed4 frag(v2f i):SV_Target {float3 n=normalize(i.normal),l=normalize(float3(.4,.9,-.6)),v=normalize(_WorldSpaceCameraPos.xyz-i.world);float d=max(0,dot(n,l));float s=pow(max(0,dot(n,normalize(l+v))),48)*.18;return fixed4(_Color.rgb*(.24+.76*d)+s,1);}
 ENDCG
 }
} FallBack "Unlit/Color"
}