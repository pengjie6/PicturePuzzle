#ifndef WMELON_LIGHTING
#define WMELON_LIGHTING

// ---------------------------------------------------------------------------
// GLES2 / WebGL1 兼容（2026-12-11）
//
// GLSL ES 1.00 规定 for 循环的边界必须是编译期常量，不能与 uniform 比较。
// 原写法 `for (i = 0; i < GetAdditionalLightsCount(); i++)` 在 WebGL1 上会被
// Unity 的 HLSLcc 翻成动态循环，报：
//   ERROR: 'u_xlati_loop_1' : Loop index cannot be compared with non-constant expression
// 整个 shader variant 编译失败（日志里的
//   Note: Creation of internal variant of shader 'WMelon/Universal' failed.）
// 材质于是完全不渲染 —— 表现为拼图方块一个都不显示。
//
// 改成「常量上界 + 提前 break」，运行语义与原写法一致。
// 8 远大于本项目 URP 的每物体附加光源上限（AdditionalLightsPerObjectLimit = 4）。
// ---------------------------------------------------------------------------
#ifndef WMELON_MAX_ADDITIONAL_LIGHTS
    #define WMELON_MAX_ADDITIONAL_LIGHTS 8
#endif

float3 ShadowAtten(float3 positionWS)
{
	float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
	Light mainLight = GetMainLight(shadowCoord);

	float atten = mainLight.shadowAttenuation;

	int count = GetAdditionalLightsCount();

	for(int i = 0; i < WMELON_MAX_ADDITIONAL_LIGHTS; i++)
	{
		if (i >= count) break;

		Light additionalLight = GetAdditionalLight(i, positionWS);
		
		atten += AdditionalLightRealtimeShadow(i, positionWS, additionalLight.direction) * additionalLight.distanceAttenuation;
	}

	return atten;
}

half3 LightColor(half3 positionWS)
{
	half4 shadowCoord = TransformWorldToShadowCoord(positionWS);
	Light mainLight = GetMainLight(shadowCoord, positionWS, 1);

	half3 color = mainLight.color;

	int count = GetAdditionalLightsCount();

	for(int i = 0; i < WMELON_MAX_ADDITIONAL_LIGHTS; i++)
	{
		if (i >= count) break;

		Light additionalLight = GetAdditionalLight(i, positionWS);

		color += additionalLight.color * additionalLight.distanceAttenuation;
	}

	return color;
}

half3 LightDirection(half3 positionWS) {
	half4 shadowCoord = TransformWorldToShadowCoord(positionWS);
	Light mainLight = GetMainLight(shadowCoord);

	return _CustomLightDirectionOn ? normalize(_CustomLightDirection) : mainLight.direction;
}

float3 LightColor(float3 positionWS)
{
	float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
	Light mainLight = GetMainLight(shadowCoord, positionWS, 1);

	float3 color = mainLight.color;

	int count = GetAdditionalLightsCount();

	for(int i = 0; i < WMELON_MAX_ADDITIONAL_LIGHTS; i++)
	{
		if (i >= count) break;

		Light additionalLight = GetAdditionalLight(i, positionWS);

		color += additionalLight.color * additionalLight.distanceAttenuation;
	}

	return color;
}

float3 LightDirection(float3 positionWS) {
	float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
	Light mainLight = GetMainLight(shadowCoord);

	return _CustomLightDirectionOn ? normalize(_CustomLightDirection) : mainLight.direction;
}

#endif
