Shader "Hidden/ItemSense/Outline"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "black" {}
        _DepthBias ("Depth Bias", Float) = 0.05
        _UseDepth ("Use Depth Occlusion", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }

        // Pass 0: Mask pass - draws item meshes with premultiplied per-item color/alpha into _MaskRT.
        // Uses _CameraDepthTexture for opt-in occlusion so we never depend on CameraTarget MSAA/depth attachment match.
        Pass
        {
            Name "Mask"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One One
            BlendOp Max

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _SenseColor;
            float _DepthBias;
            float _UseDepth;
            sampler2D_float _CameraDepthTexture;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float viewDepth : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                o.viewDepth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_UseDepth > 0.5)
                {
                    float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                    float sceneDepth = LinearEyeDepth(rawDepth);
                    if (i.viewDepth > sceneDepth + _DepthBias)
                    {
                        discard;
                    }
                }

                float a = saturate(_SenseColor.a);
                return fixed4(_SenseColor.rgb * a, a);
            }
            ENDCG
        }

        // Pass 1: Separable Gaussian Blur (set _BlurStep = (dx, 0) or (0, dy)).
        Pass
        {
            Name "Blur"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float2 _BlurStep;

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * 0.2270270270;
                c += tex2D(_MainTex, i.uv + _BlurStep * 1.3846153846) * 0.3162162162;
                c += tex2D(_MainTex, i.uv - _BlurStep * 1.3846153846) * 0.3162162162;
                c += tex2D(_MainTex, i.uv + _BlurStep * 3.2307692308) * 0.0702702703;
                c += tex2D(_MainTex, i.uv - _BlurStep * 3.2307692308) * 0.0702702703;
                return c;
            }
            ENDCG
        }

        // Pass 2: Composite crisp silhouette rim + soft outer glow + optional subtle inner tint.
        // Uses premultiplied alpha output so outlines stay vibrant in both bright sun and dark interiors.
        Pass
        {
            Name "Composite"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;     // _MaskRT
            sampler2D _BlurTex;     // _BlurRT
            float4 _MainTex_TexelSize;
            float _OutlineThickness;
            float _OutlineIntensity;
            float _GlowIntensity;
            float _InnerTint;

            fixed4 SampleMax(float2 uv, fixed4 current)
            {
                fixed4 s = tex2D(_MainTex, uv);
                return s.a > current.a ? s : current;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 center = tex2D(_MainTex, i.uv);
                float inside = center.a;

                // 8-direction dilation for a razor-sharp silhouette rim around the exact object shape.
                float2 texel = _MainTex_TexelSize.xy * max(0.5, _OutlineThickness);
                fixed4 best = fixed4(0, 0, 0, 0);
                best = SampleMax(i.uv + float2( texel.x,  0.0), best);
                best = SampleMax(i.uv + float2(-texel.x,  0.0), best);
                best = SampleMax(i.uv + float2( 0.0,  texel.y), best);
                best = SampleMax(i.uv + float2( 0.0, -texel.y), best);

                float2 diag = texel * 0.70710678;
                best = SampleMax(i.uv + float2( diag.x,  diag.y), best);
                best = SampleMax(i.uv + float2(-diag.x,  diag.y), best);
                best = SampleMax(i.uv + float2( diag.x, -diag.y), best);
                best = SampleMax(i.uv + float2(-diag.x, -diag.y), best);

                float outside = saturate(1.0 - inside);
                float rimMask = saturate(best.a * outside);
                float3 rimRgb = best.a > 0.001 ? (best.rgb / best.a) : float3(0, 0, 0);
                float rimAlpha = saturate(rimMask * _OutlineIntensity);

                // Soft outer halo from half-res blurred mask.
                fixed4 blur = tex2D(_BlurTex, i.uv);
                float3 glowRgb = blur.a > 0.001 ? (blur.rgb / blur.a) : float3(0, 0, 0);
                float glowAlpha = saturate(blur.a * _GlowIntensity * outside);

                // Optional subtle inner tint.
                float3 fillRgb = center.a > 0.001 ? (center.rgb / center.a) : float3(0, 0, 0);
                float fillAlpha = saturate(inside * _InnerTint);

                float fg = saturate(rimAlpha + glowAlpha * (1.0 - rimAlpha));
                float outAlpha = saturate(fg + fillAlpha * (1.0 - fg));
                float3 outRgb =
                    rimRgb * rimAlpha +
                    glowRgb * glowAlpha * (1.0 - rimAlpha) +
                    fillRgb * fillAlpha * (1.0 - fg);

                return fixed4(outRgb, outAlpha);
            }
            ENDCG
        }

        // Pass 3: World-space scan wave. A bright front sweeps outward, fainter rings follow it in time
        // with the pulse sound, and everything it touches stays lit for a moment before fading.
        Pass
        {
            Name "PulseWave"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D_float _CameraDepthTexture;
            float4 _CameraDepthTexture_TexelSize;
            float4x4 _ItemSenseInvProj;
            float4x4 _ItemSenseCamToWorld;
            float4 _PulseOrigin;
            float4 _PulseWaveColor;
            float _WaveElapsed;
            float _WaveSpeed;
            float _WaveReach;
            float _WaveWidth;
            float _WaveTrail;
            float _WaveIntensity;

            float hash21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float echoRing(float age, float delay)
            {
                float x = (age - delay) / 0.05;
                return exp(-x * x);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                float eyeDepth = LinearEyeDepth(rawDepth);
                float2 ndc = i.uv * 2.0 - 1.0;
                float4 viewRay = mul(_ItemSenseInvProj, float4(ndc.x, ndc.y, 1.0, 1.0));
                float3 viewDir = viewRay.xyz / max(0.0001, abs(viewRay.w));
                float3 viewPos = viewDir * (eyeDepth / max(0.0001, -viewDir.z));
                float3 worldPos = mul(_ItemSenseCamToWorld, float4(viewPos, 1.0)).xyz;
                float3 dx = ddx(worldPos);
                float3 dy = ddy(worldPos);

                float dist = length(worldPos - _PulseOrigin.xyz);
                float reach = max(1.0, _WaveReach);
                float speed = max(0.1, _WaveSpeed);
                float front = reach * (1.0 - exp(-_WaveElapsed * speed / reach));
                float behind = front - dist;
                if (Linear01Depth(rawDepth) > 0.995 || dist > reach * 0.97 || behind < -0.4)
                {
                    return fixed4(0, 0, 0, 0);
                }

                // Keep the wave off the player's camera, hands, and immediate steering wheel / feet.
                float nearFade = smoothstep(1.1, 3.0, eyeDepth) * smoothstep(0.6, 2.4, dist);

                // Full strength across the scan radius (half the reach), then dissolving beyond it.
                float rangeFade = 1.0 - smoothstep(reach * 0.5, reach * 0.95, dist);

                // Seconds since the front swept over this point.
                float age = _WaveElapsed + (reach / speed) * log(1.0 - dist / reach);

                float width = max(0.25, _WaveWidth);
                float lead = behind >= 0.0 ? exp(-behind / (width * 0.4)) : saturate(1.0 + behind / 0.15);
                float echoes = echoRing(age, 0.27) * 0.42 + echoRing(age, 0.54) * 0.24 + echoRing(age, 0.86) * 0.12;
                float wake = age > 0.0 ? exp(-age * 3.0 / max(0.1, _WaveTrail)) : 0.0;

                // Flat world-space cells on whichever way the surface faces.
                float3 n = abs(cross(dy, dx));
                float2 uv = n.y >= max(n.x, n.z) ? worldPos.xz : (n.x > n.z ? worldPos.zy : worldPos.xy);
                uv *= 1.6;
                float2 fw = max(fwidth(uv), 0.0001);
                float2 g = abs(frac(uv - 0.5) - 0.5) / (fw * 1.2);
                float detail = saturate(1.4 - max(fw.x, fw.y) * 3.0);
                float gridLine = (1.0 - saturate(min(g.x, g.y))) * detail;
                float h = hash21(floor(uv));
                float cell = step(0.72, h) * detail * exp(-max(0.0, age) * (1.5 + 14.0 * (h - 0.72)));

                // Device depth is linear across a flat surface, so this only picks out edges of objects.
                float2 px = _CameraDepthTexture_TexelSize.xy * 1.25;
                float around = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv + float2(px.x, 0))
                    + SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv - float2(px.x, 0));
                float above = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv + float2(0, px.y))
                    + SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv - float2(0, px.y));
                float bend = (abs(around - 2.0 * rawDepth) + abs(above - 2.0 * rawDepth)) / max(rawDepth, 0.000001);
                float edge = smoothstep(0.015, 0.09, bend);

                float glow = lead + echoes + wake * (0.13 + gridLine * 0.30 + cell * 0.26 + edge * 0.75);
                glow *= _WaveIntensity * nearFade * rangeFade;
                if (glow <= 0.002)
                {
                    return fixed4(0, 0, 0, 0);
                }

                // Mostly added light, with enough cover to stay readable on bright ground.
                float3 col = _PulseWaveColor.rgb * glow + lead * lead * 0.35 * _WaveIntensity * nearFade * rangeFade;
                return fixed4(col, saturate(glow * 0.55));
            }
            ENDCG
        }
    }

    Fallback Off
}
