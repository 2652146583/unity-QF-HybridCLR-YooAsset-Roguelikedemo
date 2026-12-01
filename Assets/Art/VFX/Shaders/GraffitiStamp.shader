Shader "CardboardKeep/UI/GraffitiStamp"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI compatibility texture", 2D) = "white" {}
        _InkColor ("马克笔描边", Color) = (.07,.13,.26,1)
        _AccentColor ("蜡笔印记颜色", Color) = (1,.32,.06,1)
        _Roughness ("纸边与笔触", Range(0,.05)) = .018
        _DotDensity ("纸板纹理密度", Range(8,64)) = 30
        [Toggle(SKILL_SIMPLE)] _Simple ("简化档", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local __ SKILL_SIMPLE
            #pragma multi_compile_local __ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local __ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex:POSITION; fixed4 color:COLOR; float4 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float4 uv:TEXCOORD0; float4 local:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            fixed4 _InkColor, _AccentColor;
            float _Roughness, _DotDensity;
            float4 _ClipRect;
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color; o.uv=v.uv; return o;
            }
            float disk(float r,float edge,float aa) { return 1-smoothstep(edge-aa,edge+aa,r); }
            float band(float r,float center,float width,float aa) { return 1-smoothstep(width-aa,width+aa,abs(r-center)); }
            float segment(float2 p,float2 a,float2 b) { float2 v=b-a; return length(p-a-v*saturate(dot(p-a,v)/dot(v,v))); }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=(i.uv.xy-.5)*2;
                float r=length(p), t=saturate(i.uv.z);
                float stage=floor(i.uv.w+.001), strength=frac(i.uv.w)*10;
                float aa=max(fwidth(r)*1.2,.003), outline=0, alpha=0;
                fixed3 paint=i.color.rgb;
                #ifndef SKILL_SIMPLE
                    float angle=atan2(p.y,p.x+.00001);
                    float rough=(sin(p.x*47+p.y*13)+sin(p.y*53-p.x*17))*.5*_Roughness;
                #else
                    float rough=0;
                #endif
                if(stage<.5) // 铅笔虚线圈：外边界等于实际伤害半径。
                {
                    float d=r+rough;
                    float ring=band(d,.84,.024,aa);
                    float dash=1;
                    #ifndef SKILL_SIMPLE
                        dash=step(.22,frac((angle+3.141593)*3.1831));
                        alpha+=band(d,.77,.014,aa)*step((angle+3.141593)/6.283185,t)*.9;
                        float hatch=step(.84,frac((p.x+p.y)*13));
                        alpha+=disk(d,.76,aa)*hatch*.07;
                    #endif
                    alpha+=ring*dash+disk(d,.78,aa)*.035;
                    outline=saturate(ring-band(d,.84,.012,aa))*dash;
                    // 纸上的十字定位标记。
                    float cross=min(segment(p,float2(-.13,0),float2(.13,0)),segment(p,float2(0,-.13),float2(0,.13)));
                    alpha=max(alpha,disk(cross,.014,aa)*.6);
                }
                else if(stage<1.5) // 切角纸板印章，瓦楞纹理、胶带、粗蜡笔闪电。
                {
                    float2 q=abs(p);
                    float edge=max(max(q.x-.66,q.y-.53),(q.x+q.y-1.08)*.7071)+rough;
                    alpha=disk(edge,0,aa)*(1-smoothstep(.58,1,t));
                    outline=band(edge,-.025,.025,aa);
                    float inset=max(q.x-.56,q.y-.43);
                    outline=max(outline,band(inset,0,.012,aa)*.75);
                    #ifndef SKILL_SIMPLE
                        float corrugation=step(.84,frac((p.x+p.y*.15)*_DotDensity*.4));
                        paint*=1-corrugation*.12;
                        float tape=step(abs(p.x+.39),.18)*step(abs(p.y-.37),.075);
                        paint=lerp(paint,fixed3(1,.88,.59),tape*.8);
                    #endif
                    float bolt=min(segment(p,float2(.07,.32),float2(-.19,-.01)),
                        min(segment(p,float2(-.19,-.01),float2(.16,.01)),segment(p,float2(.16,.01),float2(-.07,-.32))));
                    paint=lerp(paint,_InkColor.rgb,disk(bolt,.092,aa));
                    paint=lerp(paint,_AccentColor.rgb,disk(bolt,.055,aa));
                }
                else if(stage<2.5) // 粗描边漫画命中星，白芯到橙黄回弹。
                {
                    float edge=.34;
                    #ifndef SKILL_SIMPLE
                        edge+=pow(saturate(cos(angle*6)),6)*.42;
                    #else
                        r=abs(p.x)+abs(p.y); edge=.64;
                    #endif
                    alpha=disk(r,edge,aa)*pow(1-t,.7);
                    outline=band(r,edge-.025,.035,aa);
                    paint=lerp(fixed3(1,1,.92),paint,saturate(t*1.6));
                }
                else if(stage<3.5) // 蜡笔冲击波，粗线与白色高光。
                {
                    float growth=1-pow(1-t,3);
                    float d=r+rough, radius=.11+growth*.73;
                    float wave=band(d,radius,.045*(1-t)+.014,aa);
                    outline=saturate(wave-band(d,radius,.022*(1-t)+.006,aa));
                    alpha=wave*pow(1-t,.3);
                    paint=lerp(paint,fixed3(1,1,.84),band(d,radius-.015,.008,aa)*.7);
                }
                else if(stage<4.5) // 折角纸屑，明暗折面。
                {
                    float edge=max(max(abs(p.x)-.72,abs(p.y)-.65),(abs(p.x)+abs(p.y)-1.22)*.707);
                    alpha=disk(edge,0,aa)*(1-smoothstep(.55,1,t));
                    outline=band(edge,-.04,.04,aa);
                    paint*=lerp(.62,1.12,step(p.x+p.y,0));
                }
                else if(stage<5.5) // 地面蜡笔扫痕，保持半透明不遮挡敌人。
                {
                    float edge=.61;
                    #ifndef SKILL_SIMPLE
                        edge+=sin(angle*7)*.10+sin(angle*13)*.045;
                    #endif
                    float body=disk(r+rough,edge,aa);
                    float streak=step(.35,frac((p.x+p.y*.3)*18));
                    alpha=body*(.08+.16*streak)*(1-t);
                    outline=band(r+rough,edge,.012,aa)*.3;
                }
                else // 放射速度线，端部尖锐的手绘笔触。
                {
                    float width=.24*(1-p.y*.42);
                    float d=max(abs(p.x)-width,abs(p.y)-.75)+rough;
                    alpha=disk(d,0,aa)*(1-t);
                    outline=band(d,-.04,.04,aa);
                }
                fixed4 col=fixed4(lerp(paint,_InkColor.rgb,saturate(outline)),saturate(alpha*strength)*i.color.a);
                #ifdef UNITY_UI_CLIP_RECT
                    col.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(col.a-.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
