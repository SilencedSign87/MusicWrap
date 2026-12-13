
sampler2D Input : register(s0);

// x = time 0..1
float4 Time : register(c0);

// x = distortion strength
float4 Strength : register(c1);

float4 TintColor : register(c2);

// x = tint blend factor 0..1
float4 TintOpacity : register(c3);

// x = noise amplitude
float4 NoiseOpacity : register(c4);

// xyz = random seeds
float4 Seeds : register(c5);

static const float TAU = 6.28318530718;
static const float MinTintFactor = 0.35;


// --------------------------------------------------
// Directional waves
// --------------------------------------------------

float directionalWave(
    float2 p,
    float2 normal,
    float frequency,
    float t,
    float speed,
    float phase)
{
    float position = dot(p, normal) * frequency;

    return sin(position + t * speed + phase);
}


// --------------------------------------------------
// Interference warp
// --------------------------------------------------

float2 interferenceWarp(float2 uv, float t)
{
    float2 p = uv - 0.5;

    // Random orientations
    float angleA = Seeds.x * TAU;
    float angleB = Seeds.y * TAU;
    float angleC = Seeds.z * TAU;

    float2 normalA = float2(cos(angleA), sin(angleA));
    float2 normalB = float2(cos(angleB), sin(angleB));
    float2 normalC = float2(cos(angleC), sin(angleC));

    // Flow directions perpendicular to wave normals
    float2 directionA = float2(-normalA.y, normalA.x);
    float2 directionB = float2(-normalB.y, normalB.x);
    float2 directionC = float2(-normalC.y, normalC.x);

    // Three waves with different spatial frequencies
    float waveA = directionalWave(
        p, normalA, 5.0, t, 0.70, Seeds.y * TAU
    );

    float waveB = directionalWave(
        p, normalB, 7.5, t, -0.43, Seeds.z * TAU
    );

    float waveC = directionalWave(
        p, normalC, 10.5, t, 0.29, Seeds.x * TAU
    );

    // Main displacement
    float2 displacement = 0;

    displacement += directionA * waveA * 0.050;
    displacement += directionB * waveB * 0.024;
    displacement += directionC * waveC * 0.011;

    // --------------------------------------------------
    // Interference peaks
    // --------------------------------------------------

    // Only activate where all three waves are near
    // their positive crests.
    float crestA = smoothstep(0.72, 0.96, waveA);
    float crestB = smoothstep(0.72, 0.96, waveB);
    float crestC = smoothstep(0.72, 0.96, waveC);

    // Sparse constructive interference
    float interference = crestA * crestB * crestC;

    // Small additional drag at interference peaks
    float2 interferenceDrag =
        directionA * waveA +
        directionB * waveB +
        directionC * waveC;

    displacement += interferenceDrag * interference * 0.010;

    return displacement;
}


// --------------------------------------------------
// Color processing
// --------------------------------------------------

float Lum(float3 c)
{
    return dot(c, float3(0.30, 0.59, 0.11));
}

float Saturation(float3 c)
{
    float hi = max(c.r, max(c.g, c.b));
    float lo = min(c.r, min(c.g, c.b));

    return hi > 1e-6 ? (hi - lo) / hi : 0.0;
}

float3 Overlay(float3 base, float3 blend)
{
    float3 lo = 2.0 * base * blend;

    float3 hi =
        1.0 - 2.0 * (1.0 - base) * (1.0 - blend);

    return lerp(lo, hi, step(0.5, base));
}

float DetailPreservation(float3 color)
{
    float satWeight =
        smoothstep(0.15, 0.60, Saturation(color));

    float lumWeight =
        smoothstep(
            0.20,
            0.60,
            abs(Lum(color) - 0.5) * 2.0
        );

    return saturate(
        satWeight * 0.7 +
        lumWeight * 0.3
    );
}


// --------------------------------------------------
// Procedural noise
// --------------------------------------------------

float random(float2 uv)
{
    return frac(
        sin(dot(uv, float2(12.9898, 78.233))) *
        43758.5453
    );
}


// --------------------------------------------------
// Main
// --------------------------------------------------

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float t = Time.x * TAU;
    float k = Strength.x;

    // New interference-based displacement
    float2 displacement = interferenceWarp(uv, t);

    // Limit maximum displacement
    float displacementLength = length(displacement);

    const float MaxDisplacement = 0.085;

    if (displacementLength > MaxDisplacement)
    {
        displacement *= MaxDisplacement / displacementLength;
    }

    float2 finalUV = clamp(
        uv + displacement * k,
        0.001,
        0.999
    );

    // Only one input texture sample is necessary now
    float3 backdrop = saturate(
        tex2D(Input, finalUV).rgb
    );

    // Tint
    float detail = DetailPreservation(backdrop);

    float tintBlend =
        TintOpacity.x *
        lerp(1.0, MinTintFactor, detail);

    backdrop = lerp(
        backdrop,
        TintColor.rgb,
        tintBlend
    );

    // Noise
    float n = random(uv);

    float3 noiseColor = float3(n, n, n);

    float3 overlaid = Overlay(backdrop, noiseColor);

    float3 result = lerp(
        backdrop,
        overlaid,
        NoiseOpacity.x
    );

    return float4(saturate(result), 1.0);
}
