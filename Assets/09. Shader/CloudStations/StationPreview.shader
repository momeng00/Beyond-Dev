Shader "Beyond/Stations/RawImage"
{
    Properties
    {
        // RawImage에서 전달하는 업로드 영역 원본이다.
        [PerRendererData] _MainTex ("Station Capture", 2D) = "white" {}
        // 화면마다 지정할 수 있는 색상과 펼침 정도다.
        _Color ("Tint", Color) = (1,1,1,1)
        _In ("Open", Range(0,1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "StationPreview"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Canvas가 전달한 정점 위치, 색상, 원본 UV다.
            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 픽셀 계산에 필요한 클립 좌표와 표시 정보다.
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 팝업의 화면 복사본과 독립적인 스테이션 텍스처다.
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                // 머티리얼의 색상과 애니메이션에서 받은 펼침 정도다.
                half4 _Color;
                float _In;
            CBUFFER_END

            // 기존 펼침의 기준점인 화면 아래쪽 중앙에서 UV를 확장한다.
            Varyings Vert(Attributes input)
            {
                // RawImage의 전체 사각형은 Collider 크기를 유지한다.
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color * _Color;
                // 원본 영역 아래쪽 중앙의 정규화 좌표다.
                const float2 pivot = float2(0.5, 0.0);
                output.uv = (input.uv - pivot) / max(saturate(_In), 0.0001) + pivot;
                return output;
            }

            // 펼쳐진 영역 안에서만 촬영한 배경을 읽고 UI 색상을 반영한다.
            half4 Frag(Varyings input) : SV_Target
            {
                clip(min(input.uv, 1.0 - input.uv));
                // 촬영 카메라의 알파 대신 화면 자체의 투명도를 사용한다.
                half3 background = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                return half4(background, 1.0h) * input.color;
            }
            ENDHLSL
        }
    }
}
