using System.Reflection;
using System.Runtime.InteropServices;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Views;

/// <summary>
/// A view that shows an RGBA pixel buffer through a textured quad (NUI Renderer + Texture upload).
/// Used for the companion preview (decoded in memory, never written to disk) and the raster trail
/// overlay on Tizen API levels without VectorGraphics.CanvasView.
/// </summary>
internal sealed class RgbaSurfaceView : View
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex { public float X, Y; public Vertex(float x, float y) { X = x; Y = y; } }

    private const string VertexShader = @"
attribute mediump vec2 aPosition;
uniform mediump mat4 uMvpMatrix;
uniform mediump vec3 uSize;
varying mediump vec2 vTexCoord;
void main()
{
  vTexCoord = aPosition + vec2(0.5);
  gl_Position = uMvpMatrix * vec4(aPosition * uSize.xy, 0.0, 1.0);
}";

    private const string FragmentShader = @"
uniform sampler2D sTexture;
uniform lowp vec4 uColor;
varying mediump vec2 vTexCoord;
void main()
{
  gl_FragColor = texture2D(sTexture, vTexCoord) * uColor;
}";

    // DALi BlendMode values (the enum is not public in API 8): OFF = 0, AUTO = 1, ON = 2.
    private const int DaliBlendOff = 0;
    private const int DaliBlendOn = 2;

    private static Geometry? s_quad;
    private static Shader? s_shader;

    /// <summary>
    /// PixelData.GenerateUrl() exists from TizenFX API 9. Where it exists, frames go through a stock ImageView, with no
    /// custom shader. The custom-shader quad below drew nothing (black preview) on the Tizen 8.0 Q60C, 2026-12-09.
    /// API 8 TVs keep the shader quad, the only option there.
    /// </summary>
    private static readonly MethodInfo? s_generateUrl = typeof(PixelData).GetMethod("GenerateUrl", Type.EmptyTypes);

    public static string Backend => s_generateUrl is null ? "shader-quad" : "imageview-url";

    private readonly TextureSet _textures = new();
    private Texture? _texture;
    private int _w, _h;

    private readonly ImageView? _image;
    private PixelData? _shownPixels;
    private IDisposable? _shownUrl;

    public RgbaSurfaceView(bool blend)
    {
        if (s_generateUrl is not null)
        {
            _image = new ImageView
            {
                WidthResizePolicy = ResizePolicyType.FillToParent,
                HeightResizePolicy = ResizePolicyType.FillToParent,
                PreMultipliedAlpha = false,
            };
            Add(_image);
            return;
        }
        s_shader ??= new Shader(VertexShader, FragmentShader);
        s_quad ??= CreateQuad();
        var renderer = new Renderer(s_quad, s_shader) { BlendMode = blend ? DaliBlendOn : DaliBlendOff };
        renderer.SetTextures(_textures);
        AddRenderer(renderer);
    }

    public int PixelWidth => _w;
    public int PixelHeight => _h;

    private static Geometry CreateQuad()
    {
        var format = new PropertyMap();
        format.Add("aPosition", new PropertyValue((int)PropertyType.Vector2));
        var vb = new VertexBuffer(format);
        vb.SetData(new[] { new Vertex(-0.5f, -0.5f), new Vertex(0.5f, -0.5f), new Vertex(-0.5f, 0.5f), new Vertex(0.5f, 0.5f) });
        var g = new Geometry();
        g.AddVertexBuffer(vb);
        g.SetType(Geometry.Type.TRIANGLE_STRIP);
        return g;
    }

    /// <summary>Uploads a tightly packed RGBA8888 buffer. Must be called on the UI thread.</summary>
    public void Update(byte[] rgba, int width, int height)
    {
        if (rgba.Length < width * height * 4) throw new ArgumentException("Buffer smaller than width*height*4.", nameof(rgba));
        if (_image is not null)
        {
            var frame = new PixelData(rgba, (uint)(width * height * 4), (uint)width, (uint)height, PixelFormat.RGBA8888, PixelData.ReleaseFunction.Free);
            var url = s_generateUrl!.Invoke(frame, null);
            _image.ResourceUrl = url?.ToString() ?? "";
            // The previous frame is released only after the new one is set, so the picture never blanks.
            _shownUrl?.Dispose();
            _shownPixels?.Dispose();
            _shownUrl = url as IDisposable;
            _shownPixels = frame;
            _w = width;
            _h = height;
            return;
        }
        if (_texture is null || width != _w || height != _h)
        {
            _texture?.Dispose();
            _texture = new Texture(TextureType.TEXTURE_2D, PixelFormat.RGBA8888, (uint)width, (uint)height);
            _textures.SetTexture(0, _texture);
            _w = width;
            _h = height;
        }
        using var pixels = new PixelData(rgba, (uint)(width * height * 4), (uint)width, (uint)height, PixelFormat.RGBA8888, PixelData.ReleaseFunction.Free);
        _texture.Upload(pixels);
    }

    protected override void Dispose(DisposeTypes type)
    {
        _shownUrl?.Dispose();
        _shownPixels?.Dispose();
        _shownUrl = null;
        _shownPixels = null;
        base.Dispose(type);
    }
}
