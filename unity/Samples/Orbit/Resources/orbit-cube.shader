// A colour with some light from above on the left. It asks for no light of the scene and works with the Built-in and the Universal Render Pipeline.
Shader "PocketWasm/Orbit Cube"
{
	Properties { _Color ("Color", Color) = (1, 0.55, 0.15, 1) }
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			fixed4 _Color;
			struct v2f { float4 at : SV_POSITION; fixed light : TEXCOORD0; };
			v2f vert (appdata_base v)
			{
				v2f o;
				o.at = UnityObjectToClipPos(v.vertex);
				o.light = 0.6 + 0.4 * dot(UnityObjectToWorldNormal(v.normal), normalize(float3(-1, 2, -1.5)));
				return o;
			}
			fixed4 frag (v2f i) : SV_Target { return fixed4(_Color.rgb * i.light, 1); }
			ENDCG
		}
	}
}
