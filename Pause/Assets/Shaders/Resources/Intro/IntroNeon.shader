// The home intro's neon sign and moon (HomeIntro / IntroView).
//
// A plain sprite shader with three extras, all per renderer (property block):
//   _Clip    only the columns uv.x in [x, y) are drawn: the PAUSE logo's bars
//            and letters light one by one from the SAME protected sprite, the
//            file is never split or edited;
//   _Grey    0..1 towards greyscale (the unlit sign);
//   _Bright  multiplies the colour (0.28 unlit, up to 1.9 in the surge).
// With _Clip (0, 2), _Grey 0 and _Bright 1 it draws exactly what
// Sprites/Default draws.
//
// Lives in Resources so builds include it (loaded by name at runtime).
Shader "Pause/IntroNeon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Clip ("Column range (uv.x min, max)", Vector) = (0, 2, 0, 0)
        _Grey ("Greyscale", Range(0, 1)) = 0
        _Bright ("Brightness", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _Clip;
            half _Grey, _Bright;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                half grey = dot(c.rgb, half3(0.299, 0.587, 0.114));
                c.rgb = lerp(c.rgb, grey.xxx, _Grey) * _Bright;
                c.a *= step(_Clip.x, i.uv.x) * step(i.uv.x, _Clip.y - 1e-6);
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
