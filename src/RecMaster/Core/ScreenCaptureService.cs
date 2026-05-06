using System.Runtime.InteropServices;
using RecMaster.Models;
using SharpDX;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Device = SharpDX.Direct3D11.Device;
using MapFlags = SharpDX.Direct3D11.MapFlags;
using Resource = SharpDX.DXGI.Resource;

namespace RecMaster.Core;

/// <summary>
/// Captures the desktop via DXGI Desktop Duplication (GPU-accelerated, low-latency).
/// </summary>
public sealed class ScreenCaptureService : IDisposable
{
    private Device? _device;
    private OutputDuplication? _duplication;
    private Texture2D? _stagingTexture;
    private int _width;
    private int _height;
    private bool _disposed;

    public int Width => _width;
    public int Height => _height;

    public static List<MonitorInfo> EnumerateMonitors()
    {
        var monitors = new List<MonitorInfo>();
        using var factory = new Factory1();
        using var adapter = factory.GetAdapter1(0);
        int index = 0;
        foreach (var output in adapter.Outputs)
        {
            var desc = output.Description;
            monitors.Add(new MonitorInfo
            {
                Index = index++,
                Name = desc.DeviceName,
                X = desc.DesktopBounds.Left,
                Y = desc.DesktopBounds.Top,
                Width = desc.DesktopBounds.Right - desc.DesktopBounds.Left,
                Height = desc.DesktopBounds.Bottom - desc.DesktopBounds.Top,
                IsPrimary = desc.IsAttachedToDesktop && index == 1
            });
            output.Dispose();
        }
        return monitors;
    }

    public void Initialize(int monitorIndex)
    {
        _device = new Device(SharpDX.Direct3D.DriverType.Hardware,
            DeviceCreationFlags.BgraSupport);

        using var factory = new Factory1();
        using var adapter = factory.GetAdapter1(0);
        using var output = adapter.GetOutput(monitorIndex);
        using var output1 = output.QueryInterface<Output1>();

        var desc = output.Description;
        _width = desc.DesktopBounds.Right - desc.DesktopBounds.Left;
        _height = desc.DesktopBounds.Bottom - desc.DesktopBounds.Top;

        _duplication = output1.DuplicateOutput(_device);

        _stagingTexture = new Texture2D(_device, new Texture2DDescription
        {
            CpuAccessFlags = CpuAccessFlags.Read,
            BindFlags = BindFlags.None,
            Format = Format.B8G8R8A8_UNorm,
            Width = _width,
            Height = _height,
            MipLevels = 1,
            ArraySize = 1,
            SampleDescription = { Count = 1, Quality = 0 },
            Usage = ResourceUsage.Staging
        });
    }

    /// <summary>
    /// Captures one frame into <paramref name="rgbBuffer"/> (BGRA32, row-major).
    /// Returns false if no new frame was available within the timeout.
    /// </summary>
    public bool TryCapture(byte[] rgbBuffer, int timeoutMs = 100)
    {
        if (_duplication is null || _stagingTexture is null || _device is null)
            throw new InvalidOperationException("Not initialized.");

        var result = _duplication.TryAcquireNextFrame(timeoutMs,
            out _, out Resource screenResource);

        if (result.Failure) return false;

        using (screenResource)
        using (var tex = screenResource.QueryInterface<Texture2D>())
        {
            _device.ImmediateContext.CopyResource(tex, _stagingTexture);
        }

        _duplication.ReleaseFrame();

        var mapped = _device.ImmediateContext.MapSubresource(
            _stagingTexture, 0, MapMode.Read, MapFlags.None);

        int rowBytes = _width * 4;
        for (int y = 0; y < _height; y++)
        {
            Marshal.Copy(mapped.DataPointer + y * mapped.RowPitch,
                rgbBuffer, y * rowBytes, rowBytes);
        }

        _device.ImmediateContext.UnmapSubresource(_stagingTexture, 0);
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stagingTexture?.Dispose();
        _duplication?.Dispose();
        _device?.Dispose();
    }
}
