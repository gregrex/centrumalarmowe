using Stride.Engine;
using System.Runtime.Versioning;

namespace Alarm112.Windows;

/// <summary>Native Stride host for the local 2D client.</summary>
[SupportedOSPlatform("windows7.0")]
internal sealed class StrideLocalGame : Stride.Engine.Game
{
    public StrideLocalGame()
    {
        AutoLoadDefaultSettings = true;
        IsFixedTimeStep = false;
        IsDrawDesynchronized = true;
        GameSystems.Add(new StrideHudRenderSystem(Services));
    }
}
