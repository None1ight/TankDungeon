Shader "Custom/SpriteOutlineGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        
        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (1,0,0,1)
        _OutlineSize ("Outline Size", Range(0, 5)) = 1
        
        [Header(Glow)]
        _GlowColor ("Glow Color", Color) = (1,1,0,0.5)
        _GlowIntensity ("Glow Intensity", Range(0, 3)) = 1
        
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
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off

        // Pass 1: 渲染外轮廓
        Pass
        {
            Name "Outline"
            Blend SrcAlpha OneMinusSrcAlpha
            
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            fixed4 _OutlineColor;
            float _OutlineSize;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityFlipSprite(IN.vertex, _Flip);
                OUT.vertex = UnityObjectToClipPos(OUT.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                #ifdef PIXELSNAP_ON
                OUT.vertex = UnityPixelSnap(OUT.vertex);
                #endif
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 texelSize = _OutlineSize / _ScreenParams.xy;
                
                // 采样8个方向
                fixed4 outline = tex2D(_MainTex, IN.texcoord + float2(texelSize.x, 0));
                outline += tex2D(_MainTex, IN.texcoord + float2(-texelSize.x, 0));
                outline += tex2D(_MainTex, IN.texcoord + float2(0, texelSize.y));
                outline += tex2D(_MainTex, IN.texcoord + float2(0, -texelSize.y));
                outline += tex2D(_MainTex, IN.texcoord + float2(texelSize.x, texelSize.y));
                outline += tex2D(_MainTex, IN.texcoord + float2(-texelSize.x, texelSize.y));
                outline += tex2D(_MainTex, IN.texcoord + float2(texelSize.x, -texelSize.y));
                outline += tex2D(_MainTex, IN.texcoord + float2(-texelSize.x, -texelSize.y));
                
                fixed4 center = tex2D(_MainTex, IN.texcoord);
                outline.a = saturate(outline.a - center.a);
                
                return _OutlineColor * outline.a;
            }
            ENDCG
        }

        // Pass 2: 渲染发光效果
        Pass
        {
            Name "Glow"
            Blend One One
            
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            fixed4 _GlowColor;
            float _GlowIntensity;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityFlipSprite(IN.vertex, _Flip);
                OUT.vertex = UnityObjectToClipPos(OUT.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                #ifdef PIXELSNAP_ON
                OUT.vertex = UnityPixelSnap(OUT.vertex);
                #endif
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(IN.texcoord) * IN.color;
                return _GlowColor * c.a * _GlowIntensity;
            }
            ENDCG
        }

        // Pass 3: 渲染原始精灵
        Pass
        {
            Name "Sprite"
            Blend One OneMinusSrcAlpha
            
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment SpriteFrag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            ENDCG
        }
    }
}