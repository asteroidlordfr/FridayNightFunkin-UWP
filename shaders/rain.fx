sampler2D Screen : register(s0);
float4 View;
float Time;
float Intensity;
float RainScale;
float3 RainColor;

float wrap(float x, float y) { return x - y * floor(x / y); }

float rand(float2 a)
{
    a = a - 1000.0 * floor(a / 1000.0);
    return frac(sin(dot(a, float2(12.9898, 78.233))) * 43758.5453);
}

float rainDist(float2 p, float scale)
{
    p *= 0.1;
    p.x += p.y * 0.1;
    p.y -= Time * 500.0 / scale;
    p.y *= 0.03;
    float ix = floor(p.x);
    p.y += wrap(ix, 2.0) * 0.5 + (rand(float2(ix, ix)) - 0.5) * 0.3;
    float iy = floor(p.y);
    float2 cell = float2(ix, iy);
    p -= cell;
    p.x += (rand(cell.yx) * 2.0 - 1.0) * 0.35;
    float2 a = abs(p - 0.5);
    float res = max(a.x * 0.8, a.y * 0.5) - 0.1;
    return rand(cell) < lerp(1.0, 0.1, Intensity) ? 1.0 : res;
}

void layer(inout float2 at, inout float3 add, inout float wet, float scale, float shift)
{
    float r = rainDist(at * scale / RainScale + shift, scale);
    if (r < 0.0)
    {
        float v = (1.0 - exp(r * 5.0)) / scale * 2.0;
        at.x += v * 10.0 * RainScale;
        at.y -= v * 2.0 * RainScale;
        add += float3(0.1, 0.15, 0.2) * v;
        wet += (1.0 - wet) * 0.75;
    }
}

float4 RainPixel(float4 position : SV_Position, float4 tint : COLOR0, float2 uv : TEXCOORD0) : SV_Target0
{
    float2 at = View.xy + uv * View.zw;
    float3 add = float3(0, 0, 0);
    float wet = 0;
    layer(at, add, wet, 1.0, 0.0);
    layer(at, add, wet, 1.8, 500.0);
    layer(at, add, wet, 2.6, 1000.0);
    layer(at, add, wet, 4.8, 1500.0);
    float3 color = tex2D(Screen, (at - View.xy) / View.zw).rgb + add;
    return float4(lerp(color, RainColor, 0.1 * wet), 1);
}

technique Rain
{
    pass P0 { PixelShader = compile ps_4_0 RainPixel(); }
}
