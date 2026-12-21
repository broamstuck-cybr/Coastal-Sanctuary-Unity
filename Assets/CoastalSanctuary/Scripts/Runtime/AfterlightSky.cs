using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CoastalSanctuary.Runtime
{
    [Serializable, VolumeComponentMenu("Sky/Coastal Afterlight")]
    [SupportedOnRenderPipeline(typeof(HDRenderPipelineAsset))]
    [SkyUniqueID(AfterlightSky.Id)]
    public sealed class AfterlightSky : SkySettings
    {
        public const int Id = 220463;
        public MaterialParameter skyMaterial = new MaterialParameter(null);

        public override Type GetSkyRendererType() => typeof(AfterlightSkyRenderer);
        public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), skyMaterial.value);
    }

    public sealed class AfterlightSkyRenderer : SkyRenderer
    {
        private static readonly int ViewDirection = Shader.PropertyToID("_PixelCoordToViewDirWS");
        private MaterialPropertyBlock properties;

        public override void Build() => properties = new MaterialPropertyBlock();
        public override void Cleanup() => properties = null;

        public override void RenderSky(BuiltinSkyParameters parameters, bool renderForCubemap, bool renderSunDisk)
        {
            var sky = ((AfterlightSky)parameters.skySettings).skyMaterial.value;
            if (!sky) return;

            properties.SetMatrix(ViewDirection, parameters.pixelCoordToViewDirMatrix);
            CoreUtils.DrawFullScreen(parameters.commandBuffer, sky, properties, renderForCubemap ? 0 : 1);
        }
    }
}
