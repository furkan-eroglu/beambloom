// Beambloom - portal: a dark opening drawn with signed distance fields, so every edge is exactly
// anti-aliased (about one screen pixel) at any resolution and the animation never shimmers.
// Shape: 0 = circle, 1 = diamond, 2 = hexagon (_Radius: the circle with the same area).
// Thin outlines sink from the rim toward the center (a tunnel), the rim stays put.
Shader "Beambloom/Portal"
{
    Properties
    {
        [MainTexture] _MainTex ("Texture (unused)", 2D) = "white" {}
        _Shape ("Shape", Float) = 0
        _Radius ("Radius (circle of equal area, world)", Float) = 0.33
        _QuadSize ("Quad size (world)", Float) = 1
        _RimHalf ("Rim half width (world)", Float) = 0.006
        _RingHalf ("Inner ring half width (world)", Float) = 0.0042
        _Corner ("Corner rounding (world)", Float) = 0.035
        [HDR] _LineColor ("Line color", Color) = (1.66,1.73,1.8,1)
        _Fill ("Fill color", Color) = (0.055,0.068,0.115,1)
        _Rings ("Ring count", Float) = 4
        _Speed ("Rings per second", Float) = 0.32
        _Deep ("Deepest ring scale", Float) = 0.19
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Shape, _Radius, _QuadSize, _RimHalf, _RingHalf, _Corner, _Rings, _Speed, _Deep;
                float4 _LineColor, _Fill;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.p = (v.uv - 0.5) * _QuadSize;
                o.color = v.color;
                return o;
            }

            // Signed distance (world units, negative inside) to the portal outline at scale 1.
            float ShapeSdf(float2 p)
            {
                float r = _Radius, c = _Corner;
                if (_Shape < 0.5) return length(p) - r;
                if (_Shape < 1.5)
                {
                    // Diamond: a square turned 45 degrees, same area as the circle (half side = r * sqrt(pi) / 2).
                    float2 q = abs(float2(p.x + p.y, p.y - p.x) * 0.70710678);
                    float h = r * 0.88622693 - c;
                    float2 d = q - h;
                    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - c;
                }
                // Hexagon with flat top and bottom, same area as the circle (apothem = r * sqrt(pi / (2 * sqrt 3))).
                const float3 k = float3(-0.8660254, 0.5, 0.57735027);
                float a = r * 0.95231657 - c;
                float2 q = abs(p);
                q -= 2.0 * min(dot(k.xy, q), 0.0) * k.xy;
                q -= float2(clamp(q.x, -k.z * a, k.z * a), a);
                return length(q) * sign(q.y) - c;
            }

            // Coverage of a line of half width w along the zero set of d (aa = pixel footprint in world units).
            float Line(float d, float w, float aa) { return saturate((w - abs(d)) / aa + 0.5); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.p;
                float d = ShapeSdf(p);
                // One screen pixel in world units. Taken from the position (an affine mapping, the same for every
                // pixel), not from fwidth(d): derivatives of d are computed per 2x2 pixel block, which made corners
                // anti-alias slightly differently on each side. All distances here are exact (gradient length 1).
                float aa = max(max(length(ddx(p)), length(ddy(p))), 1e-5);

                // Dark opening up to the middle of the rim line.
                float fill = saturate(-d / aa + 0.5);

                // Rim.
                float lineA = Line(d, _RimHalf, aa);

                // Rings sinking inward. Each ring is the outline scaled by s; scaling a distance field keeps it
                // exact, so every ring is just as crisp. Scale falls off exponentially (even perspective steps).
                float t0 = _Time.y * _Speed;
                for (int k = 0; k < 8; k++)
                {
                    if (k >= (int)_Rings) break;
                    float t = frac(t0 + k / _Rings);
                    float s = exp2(log2(_Deep) * t) * 0.84;
                    float dk = ShapeSdf(p / s) * s;
                    float w = _RingHalf * lerp(1.0, 0.7, t);
                    float fade = smoothstep(0.0, 0.22, t) * pow(1.0 - t, 1.4) * 0.78;
                    lineA = max(lineA, Line(dk, w, aa) * fade);
                }

                // Faint light just inside the rim, falling into darkness toward the center.
                float inner = exp(-max(-d, 0.0) / 0.03) * 0.05 * fill;

                half3 col = lerp(_Fill.rgb, _LineColor.rgb, saturate(lineA + inner));
                half alpha = saturate(max(fill, lineA)) * i.color.a;
                return half4(col * i.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
