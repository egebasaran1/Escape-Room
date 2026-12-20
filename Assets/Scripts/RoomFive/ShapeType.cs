using UnityEngine;

namespace RoomFive
{
    public enum ShapeType
    {
        Circle,
        Square,
        Rectangle,
        Star
    }

    internal static class LedVisualUtility
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static void ApplyColor(Renderer targetRenderer, Color color, float emissionIntensity)
        {
            if (targetRenderer == null)
                return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(LegacyColorId, color);
            block.SetColor(EmissionColorId, color * emissionIntensity);
            targetRenderer.SetPropertyBlock(block);
        }
    }
}
