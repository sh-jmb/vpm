// Cor de destaque da janela Chuva no Corpo. So existe no editor, nunca vai no avatar.
Shader "Hidden/ShJmb/ChuvaRealce"
{
    Properties
    {
        _Cor ("Cor", Color) = (1, .32, .62, .5)
        _Borda ("Borda", Float) = .4
        [Enum(UnityEngine.Rendering.CompareFunction)] _Teste ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" }
        Pass
        {
            Cull Off ZWrite Off ZTest [_Teste] Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            // pinta cada ponto uma vez so, mesmo onde a malha se sobrepoe
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp NotEqual Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Cor; float _Borda;
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };
            v2f vert(appdata_base i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.n = UnityObjectToWorldNormal(i.normal);
                o.v = WorldSpaceViewDir(i.vertex);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float b = 1 - abs(dot(normalize(i.n), normalize(i.v)));
                return fixed4(_Cor.rgb, saturate(_Cor.a + _Borda * b * b));
            }
            ENDCG
        }
    }
}
