struct PixelShaderInput
{
    float2 UV    : UV;
};

Texture2D g_texture : register(t0);
SamplerState g_sampler : register(s0);

float4 main( PixelShaderInput IN ) : SV_Target
{
    //return float4(IN.UV, 0, 1);
    return g_texture.Sample(g_sampler, IN.UV);
}
