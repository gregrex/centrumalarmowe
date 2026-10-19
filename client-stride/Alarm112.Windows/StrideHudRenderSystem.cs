using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Games;
using Stride.Graphics;
using System.Runtime.Versioning;

namespace Alarm112.Windows;

/// <summary>
/// Small code-native 2D compositor used by the local Stride launcher until the
/// authored Stride scene/assets are imported. It deliberately uses only SpriteBatch
/// primitives, so the same layout can later be replaced by a Stride UI page.
/// </summary>
[SupportedOSPlatform("windows7.0")]
internal sealed class StrideHudRenderSystem : GameSystemBase
{
    private SpriteBatch? _sprites;
    private Texture? _pixel;

    public StrideHudRenderSystem(IServiceRegistry services) : base(services)
    {
        Enabled = true;
        Visible = true;
        DrawOrder = 100;
    }

    protected override void LoadContent()
    {
        base.LoadContent();
        _sprites = new SpriteBatch(GraphicsDevice, 1, 1);
        _pixel = Texture.New2D(GraphicsDevice, 1, 1, PixelFormat.R8G8B8A8_UNorm,
            new byte[] { 255, 255, 255, 255 }, TextureFlags.ShaderResource);
    }

    public override void Draw(GameTime gameTime)
    {
        if (_sprites is null || _pixel is null || Game is not IGame game)
            return;

        var context = game.GraphicsContext;
        _sprites.Begin(context, SpriteSortMode.Deferred, null);

        // Portrait-safe command wall: map, incident rail, units rail, action bar.
        Fill(0, 0, 1080, 112, new Color4(0.04f, 0.11f, 0.18f, 1f));
        Fill(0, 112, 232, 1680, new Color4(0.05f, 0.14f, 0.21f, 1f));
        Fill(848, 112, 232, 1680, new Color4(0.05f, 0.14f, 0.21f, 1f));
        Fill(246, 128, 586, 1420, new Color4(0.04f, 0.18f, 0.20f, 1f));
        Fill(0, 1560, 1080, 232, new Color4(0.03f, 0.10f, 0.16f, 1f));
        Fill(0, 108, 1080, 5, new Color4(1f, 0.30f, 0.27f, 1f));
        Fill(520, 710, 36, 36, new Color4(1f, 0.30f, 0.27f, 1f));
        Fill(360, 1120, 30, 30, new Color4(0.39f, 0.84f, 0.82f, 1f));
        Fill(660, 970, 30, 30, new Color4(0.96f, 0.74f, 0.35f, 1f));
        _sprites.End();
    }

    private void Fill(float x, float y, float width, float height, Color4 color) =>
        _sprites!.Draw(_pixel!, new Stride.Core.Mathematics.RectangleF(x, y, width, height), color, new Color4(0f, 0f, 0f, 0f));

    protected override void Destroy()
    {
        _pixel?.Dispose();
        _sprites?.Dispose();
        base.Destroy();
    }
}
