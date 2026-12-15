// Beambloom - ice block, ice shards and the rocket, drawn with signed distance fields like the portal:
// every edge is anti-aliased over exactly one screen pixel at any resolution, the same on every side.
// _Kind: 0 = ice block over a frozen flower, 1 = one ice shard (triangle _A _B _C), 2 = rocket (nose up).
Shader "Beambloom/IceRocket"
{
    Properties
    {
        [MainTexture] _MainTex ("Texture (unused)", 2D) = "white" {}
        _Kind ("Kind", Float) = 0
        _QuadSize ("Quad size (world)", Float) = 1.4
        _Half ("Ice half size (world)", Float) = 0.5
        _Corner ("Ice corner radius (world)", Float) = 0.13
        _RimHalf ("Rim half width (world)", Float) = 0.0065
        [HDR] _LineColor ("Line color", Color) = (1.66,1.73,1.8,1)
        _Fill ("Rocket fill", Color) = (0.055,0.068,0.115,1)
        _Body ("Rocket body", Color) = (0.95,0.92,0.86,1)
        _Accent ("Rocket nose and fins", Color) = (0.96,0.42,0.40,1)
        _Nozzle ("Rocket nozzle and window frame", Color) = (0.36,0.42,0.58,1)
        _IceTop ("Ice top", Color) = (0.80,0.92,1,0.62)
        _IceBottom ("Ice bottom", Color) = (0.52,0.70,0.95,0.50)
        [HDR] _Window ("Rocket window", Color) = (0.6,0.75,1,1)
        _Lit ("Rocket fuse lit (0-1)", Float) = 0
        _A ("Shard corner A", Vector) = (0,0,0,0)
        _B ("Shard corner B", Vector) = (0,0,0,0)
        _C ("Shard corner C", Vector) = (0,0,0,0)
        _Phase ("Sheen phase offset", Float) = 0
        _Scale ("Rocket scale (line widths stay the same)", Float) = 1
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
                float _Kind, _QuadSize, _Half, _Corner, _RimHalf, _Lit, _Phase, _Scale;
                float4 _LineColor, _Fill, _Body, _Accent, _Nozzle, _IceTop, _IceBottom, _Window, _A, _B, _C;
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

            // ---- exact distance functions (negative inside) ----
            float SdBox(float2 p, float2 h, float r)
            {
                float2 d = abs(p) - (h - r);
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r;
            }
            float SdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float t = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * t);
            }
            float SdTriangle(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }
            // Vertical vesica (two circles of radius r at x = +-d): pointed at top and bottom.
            float SdVesica(float2 p, float r, float d)
            {
                p = abs(p);
                float b = sqrt(r * r - d * d);
                return ((p.y - b) * d > p.x * b) ? length(p - float2(0.0, b)) : length(p - float2(-d, 0.0)) - r;
            }

            float Cover(float d, float aa) { return saturate(-d / aa + 0.5); }
            float Line(float d, float w, float aa) { return saturate((w - abs(d)) / aa + 0.5); }

            // Ice: pale translucent glass, lighter at the top, with a soft light band passing now and then.
            half4 Ice(float2 p, float d, float aa, float span)
            {
                float fill = Cover(d, aa);
                float t = saturate(p.y / span * 0.5 + 0.5);
                float4 ice = lerp(_IceBottom, _IceTop, t);
                float rim = Line(d, _RimHalf, aa);
                float3 col = ice.rgb;
                float a = ice.a * fill;
                // Light band sweeping across now and then.
                float s = frac(_Time.y * 0.16 + _Phase) * 3.2 - 1.1;
                float u = (p.x + p.y) / (2.0 * span) + 0.5;
                float band = exp(-pow((u - s) / 0.09, 2.0)) * 0.22 * fill;
                col += band; a = saturate(a + band * 0.6);
                col = lerp(col, _LineColor.rgb, rim);
                a = max(a, rim);
                return half4(col, a);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.p;
                float aa = max(max(length(ddx(p)), length(ddy(p))), 1e-5);
                half4 o;

                if (_Kind < 0.5)
                {
                    float d = SdBox(p, _Half.xx, _Corner);
                    o = Ice(p, d, aa, _Half);
                    float inside = Cover(d, aa);
                    float h = _Half;
                    // Inner bevel: a second, fainter outline just inside the rim.
                    float bevel = Line(SdBox(p, (h - 0.06).xx, max(_Corner - 0.06, 0.02)), 0.004, aa) * 0.42;
                    // Two glints at the top left and a small crack at the bottom right.
                    float g1 = Cover(SdSegment(p, float2(-h * 0.70, h * 0.38), float2(-h * 0.38, h * 0.70)) - 0.022, aa);
                    float g2 = Cover(SdSegment(p, float2(-h * 0.70, h * 0.14), float2(-h * 0.62, h * 0.22)) - 0.016, aa);
                    float2 k0 = float2(h * 0.86, -h * 0.30), k1 = float2(h * 0.52, -h * 0.50), k2 = float2(h * 0.38, -h * 0.86), k3 = float2(h * 0.22, -h * 0.42);
                    float crack = min(min(SdSegment(p, k0, k1), SdSegment(p, k1, k2)), SdSegment(p, k1, k3));
                    float ck = Line(crack, 0.0035, aa) * 0.55;
                    float lines = saturate(max(max(bevel, ck), max(g1 * 0.9, g2 * 0.75)) * inside);
                    o.rgb = lerp(o.rgb, _LineColor.rgb, lines);
                    o.a = max(o.a, lines);
                }
                else if (_Kind < 1.5)
                {
                    float d = SdTriangle(p, _A.xy, _B.xy, _C.xy) + 0.006;
                    o = Ice(p, d - 0.006, aa, 0.5);
                }
                else
                {
                    // Rocket pointing up: pointed body, two fins, a nozzle and a round window.
                    float sc = _Scale;
                    float2 q = p / sc - float2(0.0, 0.02);
                    float body = max(SdVesica(q, 0.4956, 0.3606), -(q.y + 0.215)) * sc;
                    float2 f = float2(abs(q.x), q.y);
                    float fin = (SdTriangle(f, float2(0.085, 0.0), float2(0.215, -0.235), float2(0.055, -0.205)) - 0.012) * sc;
                    float nozzle = SdBox(q - float2(0.0, -0.245), float2(0.058, 0.032), 0.012) * sc;
                    float hull = min(min(body, fin), nozzle);
                    // Coloured card cut-outs: cream body, coral nose and fins, slate nozzle, a small blue porthole.
                    // The right half of each part is a shade darker, like card folded down the middle.
                    float fill = Cover(hull, aa);
                    float shade = lerp(1.0, 0.86, smoothstep(-aa, aa, p.x));
                    float3 col = _Nozzle.rgb;
                    col = lerp(col, _Accent.rgb, Cover(fin, aa));
                    float bodyIn = Cover(body, aa);
                    float nose = Cover(-(q.y - 0.185) * sc, aa);
                    col = lerp(col, lerp(_Body.rgb, _Accent.rgb, nose), bodyIn);
                    // A thin dark seam where the body overlaps the fins and nozzle, and under the nose.
                    float seam = Line(body, _RimHalf, aa) * Cover(min(fin, nozzle) - _RimHalf, aa);
                    seam = max(seam, Line((q.y - 0.185) * sc, _RimHalf * 0.8, aa) * Cover(body + _RimHalf, aa));
                    col = lerp(col, col * 0.62, seam);
                    col *= shade;
                    // Porthole: slate frame, blue glass that glows when the fuse is lit, one white glint.
                    float w = (length(q - float2(0.0, 0.05)) - 0.058) * sc;
                    float frame = Cover(w - _RimHalf * 2.2, aa);
                    float glass = Cover(w + _RimHalf * 0.6, aa);
                    float3 win = lerp(_Window.rgb * 0.75, _Window.rgb * 1.7, _Lit);
                    col = lerp(col, _Nozzle.rgb, frame);
                    col = lerp(col, win, glass);
                    float hl = Cover((length(q - float2(-0.019, 0.07)) - 0.013) * sc, aa) * 0.85;
                    col = lerp(col, float3(1.0, 1.0, 1.0), hl * glass);
                    o = half4(col, fill);
                }
                o.rgb *= i.color.rgb;
                o.a *= i.color.a;
                return o;
            }
            ENDHLSL
        }
    }
}
