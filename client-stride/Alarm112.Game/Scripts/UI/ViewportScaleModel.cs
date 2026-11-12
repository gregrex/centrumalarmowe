// Engine-free letterbox/scale math for the portrait UI (docs/ui/20_..., docs/ui/51_SAFE_AREAS).
//
// Design resolution 1080 x 1800 (9:16 portrait) - the same numbers the Stride renderer
// and UIScaleManager use. StrideHudRenderSystem.UpdateLetterbox delegates here.
using System;

namespace Alarm112.Game.Scripts.UI;

public sealed class ViewportScaleModel
{
    public const float DesignWidth = 1080f;

    public const float DesignHeight = 1800f;

    public float MinTouchTargetPx { get; set; } = 96f;

    public float Scale { get; private set; } = 1f;

    public float OffsetX { get; private set; }

    public float OffsetY { get; private set; }

    public void Compute(int bufferWidth, int bufferHeight)
    {
        if (bufferWidth <= 0 || bufferHeight <= 0)
        {
            return;
        }

        Scale = MathF.Max(MathF.Min((float)bufferWidth / DesignWidth, (float)bufferHeight / DesignHeight), 0.0001f);
        OffsetX = (bufferWidth - DesignWidth * Scale) / 2f;
        OffsetY = (bufferHeight - DesignHeight * Scale) / 2f;
    }

    public float GetMinTapSize(float physicalDpi)
    {
        if (physicalDpi <= 0f)
        {
            physicalDpi = 96f;
        }

        const float designDpi = 160f;
        return MinTouchTargetPx * (designDpi / physicalDpi);
    }
}
