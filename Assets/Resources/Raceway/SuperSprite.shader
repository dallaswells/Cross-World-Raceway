Shader "Cross World Raceway/Super Sprite"
{
    Properties { [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag(Pixel i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float eye = step(.47, i.uv.x) * step(i.uv.x, .66) * step(.715, i.uv.y) * step(i.uv.y, .78);
                float leftGlove = step(.115, i.uv.x) * step(i.uv.x, .215) * step(.40, i.uv.y) * step(i.uv.y, .48);
                float rightGlove = step(.852, i.uv.x) * step(i.uv.x, .902) * step(.486, i.uv.y) * step(i.uv.y, .519);
                c.a *= max(max(eye, max(leftGlove, rightGlove)), 1 - smoothstep(.70, .97, min(c.r, min(c.g, c.b))));
                return c;
            }
            ENDCG
        }
    }
}
