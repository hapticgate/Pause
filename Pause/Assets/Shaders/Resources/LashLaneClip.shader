// Sprites/Default with a world-space clip: the vine / tentacle lash's pieces and its tell's dots show only inside the lane
// rect AttackLash lays (LashLaneClip.Set: rail to rail at BossRails.DrawnInnerEdge, the bottom of the view to its top). It is
// one global rect and one shared material, so no SpriteMask is needed (the flare's four are the board's whole mask budget)
// and the whips still batch as they did on the default material. A pixel shows when its centre is inside the rect, as the
// old per-whip SpriteMask's point-filtered square did. An unset (empty) rect clips nothing.
Shader "Pause/LashLaneClip"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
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
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _PauseLaneClip;   // xMin, yMin, xMax, yMax (world units)

            struct v2fClip
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 world    : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fClip vert(appdata_t IN)
            {
                v2fClip OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float4 local = UnityFlipSprite(IN.vertex, _Flip);
                OUT.world = mul(unity_ObjectToWorld, local).xy;
                OUT.vertex = UnityObjectToClipPos(local);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                #ifdef PIXELSNAP_ON
                OUT.vertex = UnityPixelSnap(OUT.vertex);
                #endif
                return OUT;
            }

            fixed4 frag(v2fClip IN) : SV_Target
            {
                float4 r = _PauseLaneClip;
                if (r.z > r.x && r.w > r.y)
                {
                    float2 w = IN.world;
                    clip(min(min(w.x - r.x, r.z - w.x), min(w.y - r.y, r.w - w.y)));
                }
                fixed4 c = SampleSpriteTexture(IN.texcoord) * IN.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
