// The shadow of a solid thing on the table: the thing once more, pressed flat in the direction of the light, and cut off at the edge of the table. It costs no shadow map.
Shader "PocketWasm/Shade"
{
	Properties
	{
		_Table ("Middle x and z, half sizes", Vector) = (0, 0, 1, 1)
		_High ("Its height", Float) = 0
		_Round ("Round", Float) = 0
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
		Pass
		{
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off
			Offset -1, -1
			// Two shadows on one place are not darker than one.
			Stencil { Ref 1 Comp NotEqual Pass Replace }
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float4 _Table;
			float _High, _Round;
			struct v2f { float4 at : SV_POSITION; float3 place : TEXCOORD0; };
			v2f vert (float4 vertex : POSITION)
			{
				v2f o;
				float3 p = mul(unity_ObjectToWorld, vertex).xyz, sun = float3(-0.55, 1, -0.45);
				float above = p.y - _High;
				p -= sun * above;
				o.place = float3(p.xz, above);
				o.at = mul(UNITY_MATRIX_VP, float4(p.x, _High + 0.004, p.z, 1));
				return o;
			}
			fixed4 frag (v2f i) : SV_Target
			{
				float2 to = (i.place.xy - _Table.xy) / _Table.zw;
				float outside = _Round > 0.5 ? length(to) : max(abs(to.x), abs(to.y));
				clip(min(0.985 - outside, i.place.z + 0.02));
				return fixed4(0.10, 0.10, 0.22, 0.34 * saturate(1 - i.place.z / 9));
			}
			ENDCG
		}
	}
}
