#pragma warning disable CS0618 // Suppress 'RenderTargetHandle is obsolete' in this file
#pragma warning disable CS0809
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering; // GraphicsFormat

#if UNITY_2023_1_OR_NEWER
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
#endif

// NOTE:
// This feature supports both Unity 2022.3 (Execute path)
// and Unity 6000.x (RenderGraph path).
// Do NOT remove Execute(), depth attachment, or UV flip logic.

public class WMelonOutlineFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class OutlineSettings
    {
        [Tooltip("Only objects on these layers will be rendered into the outline mask.")]
        public LayerMask outlinedLayer = ~0;

        // Renamed to avoid Unity Inspector "Type mismatch" from old serialized data.
        [Tooltip("Material using the Hidden/WMelon/OutlineCompositeURP shader.")]
        public Material compositeMaterialAsset;

        [Tooltip("When to run the outline pass.")]
        public RenderPassEvent renderEvent = RenderPassEvent.AfterRenderingOpaques;
    }

    public OutlineSettings settings = new OutlineSettings();

    OutlinePass pass;
    Material compositeMaterialInstance;

    // =========================
    // Mask RT format
    // =========================
    // WebGL1 / GLES2 不支持 R8_UNorm 作为 Render 用途（会刷屏
    // "Texture creation failed. 'R8_UNorm' is not supported for Render usage"），
    // 此时回退到 RGBA8。shader 只读 .r，视觉结果一致。
    static GraphicsFormat PickMaskFormat()
    {
        // GLES2 设备一律用 RGBA8（R8 作为渲染目标在 WebGL1 上必然失败）
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2)
            return GraphicsFormat.R8G8B8A8_UNorm;

        if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8))
            return GraphicsFormat.R8_UNorm;

        return GraphicsFormat.R8G8B8A8_UNorm;
    }

    static bool s_LoggedMaskFormat;

    // =========================
    // GLES2 / WebGL1 guard
    // =========================
    // 该后处理会请求 Color / Depth 的额外副本，并在 WebGL1 上每帧触发
    // "GL_INVALID_OPERATION: Active draw buffers with missing fragment shader outputs"，
    // 同时伴随 ShadowAuto / AutoDepth 警告，严重时拖垮整个帧循环（表现为卡在加载页）。
    // 因此 GLES2 平台直接跳过整个 Feature。
    static bool s_SkipOnGLES2;
    static bool s_SkipLogged;

    // =========================
    // Material instance handling
    // =========================
    void EnsureMaterialInstance()
    {
        if (settings.compositeMaterialAsset == null)
        {
            if (compositeMaterialInstance != null)
            {
                DestroyImmediate(compositeMaterialInstance);
                compositeMaterialInstance = null;
            }
            return;
        }

        if (compositeMaterialInstance == null)
        {
            compositeMaterialInstance = Instantiate(settings.compositeMaterialAsset);
            compositeMaterialInstance.name = settings.compositeMaterialAsset.name + " (Instance)";
            return;
        }

        if (compositeMaterialInstance.shader != settings.compositeMaterialAsset.shader)
        {
            DestroyImmediate(compositeMaterialInstance);
            compositeMaterialInstance = Instantiate(settings.compositeMaterialAsset);
            compositeMaterialInstance.name = settings.compositeMaterialAsset.name + " (Instance)";
        }
    }

    public override void Create()
    {
        s_SkipOnGLES2 = (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2);

        EnsureMaterialInstance();
        pass = new OutlinePass(settings, () => compositeMaterialInstance);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        EnsureMaterialInstance();
        if (pass != null)
            pass.SetSettings(settings);
    }
#endif

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cd = renderingData.cameraData;

        if (cd.isPreviewCamera) return;
        if (cd.cameraType != CameraType.Game) return;
        if (cd.camera == null) return;

        // GLES2 / WebGL1：跳过描边后处理（见文件顶部说明）
        if (s_SkipOnGLES2)
        {
            if (!s_SkipLogged)
            {
                s_SkipLogged = true;
                Debug.LogWarning("[WMelonOutline] GLES2/WebGL1 不支持描边后处理，已自动跳过（避免 GL_INVALID_OPERATION 与卡帧）");
            }

            return;
        }

        EnsureMaterialInstance();
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.DisposePass();

        if (compositeMaterialInstance != null)
        {
            DestroyImmediate(compositeMaterialInstance);
            compositeMaterialInstance = null;
        }
    }

    // ============================================================
    // PASS
    // ============================================================
    class OutlinePass : ScriptableRenderPass
    {
        static readonly ShaderTagId ShaderTag = new ShaderTagId("WMelonOutlineMask");

        OutlineSettings settings;
        FilteringSettings filtering;

        readonly System.Func<Material> getMaterial;

        RTHandle maskRT;
        RTHandle sceneCopyRT;

        public OutlinePass(OutlineSettings settings, System.Func<Material> getMaterial)
        {
            this.settings = settings;
            this.getMaterial = getMaterial;

            filtering = new FilteringSettings(RenderQueueRange.opaque, settings.outlinedLayer);
            renderPassEvent = settings.renderEvent;

            // GLES2 / WebGL1：该 pass 永远不会入队，就不要再向渲染器申请
            // Color / Depth 副本。否则即使 pass 没执行，URP 仍要每帧准备
            // 中间颜色贴图 + 深度拷贝 —— WebGL1 上正是这条链路最容易
            // 导致"逻辑还在跑、画面不再上屏"（表现为停在加载页、点击无反应）。
            if (!s_SkipOnGLES2)
            {
                ConfigureInput(ScriptableRenderPassInput.Color);
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
        }

        public void SetSettings(OutlineSettings newSettings)
        {
            settings = newSettings;
            filtering = new FilteringSettings(RenderQueueRange.opaque, settings.outlinedLayer);
            renderPassEvent = settings.renderEvent;
        }

        // ===========================
        // Classic path (Execute)
        // ===========================

        [System.Obsolete("OnCameraSetup is obsolete but required for compatibility path")]
        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            var camDesc = renderingData.cameraData.cameraTargetDescriptor;

            // Mask (R8, WebGL1 回退 RGBA8)
            var maskDesc = camDesc;
            maskDesc.depthBufferBits = 0;
            maskDesc.msaaSamples = 1;
            maskDesc.graphicsFormat = PickMaskFormat();

            RenderingUtils.ReAllocateIfNeeded(
                ref maskRT, maskDesc, FilterMode.Bilinear, TextureWrapMode.Clamp,
                name: "_WMelonOutlineMask");

            if (!s_LoggedMaskFormat)
            {
                s_LoggedMaskFormat = true;
                Debug.Log("[WMelonOutline] Mask RT format = " + maskDesc.graphicsFormat
                          + " / device = " + SystemInfo.graphicsDeviceType);
            }

            // Scene copy
            var sceneDesc = camDesc;
            sceneDesc.depthBufferBits = 0;

            RenderingUtils.ReAllocateIfNeeded(
                ref sceneCopyRT, sceneDesc, FilterMode.Bilinear, TextureWrapMode.Clamp,
                name: "_WMelonOutlineSceneCopy");
        }

        [System.Obsolete("Execute is obsolete but required for compatibility path")]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            var mat = getMaterial?.Invoke();
            if (mat == null)
                return;

            var renderer = renderingData.cameraData.renderer;
            RTHandle cameraColor = renderer.cameraColorTargetHandle;

            // 安全阀：任一 RT 未分配成功时直接跳过，避免下游 NullReferenceException
            // 与 "XR layout still contains active passes" 连锁报错
            if (cameraColor == null || maskRT == null || sceneCopyRT == null)
                return;

            CommandBuffer cmd = CommandBufferPool.Get("WMelon Outline (Execute)");

            // 1) Mask
            CoreUtils.SetRenderTarget(cmd, maskRT);
            CoreUtils.ClearRenderTarget(cmd, ClearFlag.Color, Color.black);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            var drawSettings = CreateDrawingSettings(
                ShaderTag, ref renderingData, SortingCriteria.CommonOpaque);

            context.DrawRenderers(
                renderingData.cullResults, ref drawSettings, ref filtering);

            // 2) Copy scene
            Blitter.BlitCameraTexture(cmd, cameraColor, sceneCopyRT);

            // 3) Composite
            cmd.SetGlobalTexture("_SceneTex", sceneCopyRT);
            cmd.SetGlobalTexture("_OutlineMask", maskRT);

            Blitter.BlitCameraTexture(cmd, sceneCopyRT, cameraColor, mat, 0);

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void DisposePass()
        {
            maskRT?.Release();
            maskRT = null;

            sceneCopyRT?.Release();
            sceneCopyRT = null;
        }

#if UNITY_2023_1_OR_NEWER
        // ===========================
        // RenderGraph path
        // ===========================
        class RGMaskPassData { public RendererListHandle rendererList; }
        class RGCopyPassData { public TextureHandle cameraColor; }
        class RGCompositePassData
        {
            public Material material;
            public TextureHandle sceneCopy;
            public TextureHandle mask;
        }

        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
        {
            var mat = getMaterial?.Invoke();
            if (mat == null)
                return;

            var cameraData = frameData.Get<UniversalCameraData>();
            var renderingData = frameData.Get<UniversalRenderingData>();
            var resources = frameData.Get<UniversalResourceData>();

            TextureHandle cameraColor = resources.activeColorTexture;
            var camDesc = cameraData.cameraTargetDescriptor;

            // Mask
            var maskDesc = camDesc;
            maskDesc.depthBufferBits = 0;
            maskDesc.msaaSamples = 1;
            maskDesc.graphicsFormat = PickMaskFormat();

            TextureHandle mask = rg.CreateTexture(new TextureDesc(maskDesc)
            {
                name = "_WMelonOutlineMask",
                clearBuffer = true,
                clearColor = Color.black
            });

            // Scene copy
            var sceneDesc = camDesc;
            sceneDesc.depthBufferBits = 0;

            TextureHandle sceneCopy = rg.CreateTexture(new TextureDesc(sceneDesc)
            {
                name = "_WMelonOutlineSceneCopy"
            });

            var rlDesc = new RendererListDesc(
                ShaderTag, renderingData.cullResults, cameraData.camera)
            {
                sortingCriteria = SortingCriteria.CommonOpaque,
                renderQueueRange = RenderQueueRange.opaque,
                layerMask = filtering.layerMask
            };

            RendererListHandle rl = rg.CreateRendererList(rlDesc);

            using (var builder = rg.AddRasterRenderPass<RGMaskPassData>(
                "WMelon Outline - Mask", out var pass))
            {
                pass.rendererList = rl;
                builder.SetRenderAttachment(mask, 0);
                builder.UseRendererList(rl);

                builder.SetRenderFunc((RGMaskPassData d, RasterGraphContext ctx) =>
                {
                    ctx.cmd.DrawRendererList(d.rendererList);
                });
            }

            using (var builder = rg.AddRasterRenderPass<RGCopyPassData>(
                "WMelon Outline - Copy", out var pass))
            {
                pass.cameraColor = cameraColor;
                builder.SetRenderAttachment(sceneCopy, 0);
                builder.UseTexture(cameraColor, AccessFlags.Read);

                builder.SetRenderFunc((RGCopyPassData d, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(
                        ctx.cmd, (RTHandle)d.cameraColor,
                        new Vector4(1, 1, 0, 0), 0f, false);
                });
            }

            using (var builder = rg.AddRasterRenderPass<RGCompositePassData>(
                "WMelon Outline - Composite", out var pass))
            {
                pass.material = mat;
                pass.sceneCopy = sceneCopy;
                pass.mask = mask;

                builder.AllowGlobalStateModification(true);
                builder.SetRenderAttachment(cameraColor, 0);
                builder.UseTexture(sceneCopy, AccessFlags.Read);
                builder.UseTexture(mask, AccessFlags.Read);

                builder.SetRenderFunc((RGCompositePassData d, RasterGraphContext ctx) =>
                {
                    ctx.cmd.SetGlobalTexture("_SceneTex", d.sceneCopy);
                    ctx.cmd.SetGlobalTexture("_OutlineMask", d.mask);

                    Blitter.BlitTexture(
                        ctx.cmd, (RTHandle)d.sceneCopy,
                        new Vector4(1, 1, 0, 0), d.material, 0);
                });
            }
        }
#endif
    }
}