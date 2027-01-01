// Solid things of the sample Script Games: light from one side and from the sky, grain of wood and stone, glass that one sees through. It asks for no light of the scene and no shadow map, and works with the Built-in and the Universal Render Pipeline. The file lies in Resources, so each build has it.
Shader "PocketWasm/Solid"
{
	Properties
	{
		_Color ("Color", Color) = (1, 1, 1, 1)
		_Flash ("Flash", Color) = (1, 1, 1, 0)
		_Low ("What is far below", Color) = (1, 1, 1, 1)
		_Kind ("0 plain, 1 wood, 2 stone, 3 glass, 4 metal", Float) = 0
		_From ("Blend from", Float) = 1
		_To ("Blend to", Float) = 0
		_Write ("Write depth", Float) = 1
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
		Pass
		{
			Blend [_From] [_To]
			ZWrite [_Write]
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			fixed4 _Color, _Flash, _Low;
			float _Kind;
			struct v2f
			{
				float4 at : SV_POSITION;
				float3 place : TEXCOORD0;
				float3 own : TEXCOORD1;
				float3 normal : TEXCOORD2;
				float3 grain : TEXCOORD3; // along the fibres, across them, and whether it is a band of metal
			};
			v2f vert (float4 vertex : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0)
			{
				v2f o;
				o.at = UnityObjectToClipPos(vertex);
				o.place = mul(unity_ObjectToWorld, vertex).xyz;
				o.own = vertex.xyz;
				o.normal = UnityObjectToWorldNormal(normal);
				o.grain = uv;
				return o;
			}
			fixed4 frag (v2f i) : SV_Target
			{
				float3 n = normalize(i.normal), sun = normalize(float3(-0.55, 1, -0.45)), eye = normalize(_WorldSpaceCameraPos - i.place);
				float3 c = lerp(_Color.rgb, float3(0.23, 0.24, 0.28), i.grain.z);
				float wood = _Kind == 1 ? 1 : 0, stone = _Kind == 2 ? 1 : 0, glass = _Kind == 3 ? 1 : 0, metal = _Kind == 4 ? 1 : i.grain.z;
				c *= 1 + wood * (1 - i.grain.z) * (0.07 * sin(i.grain.y * 46 + 1.6 * sin(i.grain.x * 2.7)) + 0.03 * sin(i.grain.y * 131 + i.grain.x * 3));
				float3 cell = floor(i.own * 15);
				c *= 1 + stone * 0.13 * (frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453) - 0.5);
				float key = saturate(dot(n, sun)), up = n.y * 0.5 + 0.5;
				float3 light = lerp(float3(0.42, 0.40, 0.46), float3(0.62, 0.68, 0.78), up) + key * float3(0.58, 0.52, 0.42);
				// It is darker where things stand on the table.
				light *= lerp(0.8, 1, saturate(i.place.y * 1.6 + 0.2));
				float shine = pow(saturate(dot(n, normalize(sun + eye))), 40) * (0.1 + 0.55 * metal + 0.9 * glass);
				float rim = pow(1 - saturate(abs(dot(n, eye))), 3);
				float3 to = c * light + shine + rim * (0.07 + 0.35 * glass);
				to = lerp(to, _Flash.rgb, _Flash.a);
				// What falls goes into the haze.
				to = lerp(to, _Low.rgb, saturate((-i.place.y - 1.5) / 13));
				return fixed4(to, lerp(1, saturate(0.32 + rim * 0.6 + shine + _Flash.a), glass));
			}
			ENDCG
		}
	}
}
