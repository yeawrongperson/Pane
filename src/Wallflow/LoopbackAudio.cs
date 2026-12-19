using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Wallflow;

internal sealed record AudioOutput(string? Id, string Name)
{
    public override string ToString() => Name;
}

internal sealed class LoopbackAudio
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _capture;
    private string? _spectrum;
    private string? _error;
    private int _stopped;

    public LoopbackAudio(string? outputId)
    {
        _capture = Task.Factory.StartNew(() => Capture(outputId, _stop.Token),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public string? Spectrum => Volatile.Read(ref _spectrum);
    public string? Error => Volatile.Read(ref _error);

    public void Stop()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0) return;
        _stop.Cancel();
        _ = _capture.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
    }

    public static IReadOnlyList<AudioOutput> ListOutputs()
    {
        var outputs = new List<AudioOutput> { new(null, "Windows default output") };
        IDeviceEnumerator? enumerator = null;
        IDeviceCollection? collection = null;
        try
        {
            enumerator = (IDeviceEnumerator)new DeviceEnumerator();
            enumerator.EnumAudioEndpoints(0, 1, out collection); // Render, active.
            collection.GetCount(out var count);
            for (uint index = 0; index < count; index++)
            {
                collection.Item(index, out var device);
                try
                {
                    device.GetId(out var id);
                    outputs.Add(new(id, ReadDeviceName(device)));
                }
                catch (COMException) { }
                finally { Release(device); }
            }
        }
        catch (COMException) { }
        finally
        {
            Release(collection);
            Release(enumerator);
        }
        return outputs;
    }

    private static string ReadDeviceName(IDevice device)
    {
        device.OpenPropertyStore(0, out var store);
        var value = new PropertyValue();
        try
        {
            var key = new PropertyKey { Format = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
            store.GetValue(ref key, out value);
            return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) ?? "Playback device" : "Playback device";
        }
        finally
        {
            PropVariantClear(ref value);
            Release(store);
        }
    }

    private void Capture(string? outputId, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            IDeviceEnumerator? enumerator = null;
            IDevice? device = null;
            try
            {
                enumerator = (IDeviceEnumerator)new DeviceEnumerator();
                if (outputId is null) enumerator.GetDefaultAudioEndpoint(0, 1, out device); // Render, Multimedia.
                else enumerator.GetDevice(outputId, out device);
                device.GetId(out var currentId);
                CaptureEndpoint(device, enumerator, currentId, outputId is null, token);
            }
            catch (COMException error) { Volatile.Write(ref _error, $"Audio capture failed (0x{error.HResult:X8}): {error.Message}"); }
            catch (NotSupportedException error) { Volatile.Write(ref _error, error.Message); }
            finally
            {
                Volatile.Write(ref _spectrum, null);
                Release(device);
                Release(enumerator);
            }
            token.WaitHandle.WaitOne(700);
        }
    }

    private void CaptureEndpoint(IDevice device, IDeviceEnumerator enumerator, string currentId, bool followDefault, CancellationToken token)
    {
        var clientId = typeof(IAudioClient).GUID;
        device.Activate(ref clientId, 23, 0, out var audioClient);
        var client = (IAudioClient)audioClient;
        ICaptureClient? capture = null;
        nint format = 0;
        var started = false;
        try
        {
            client.GetMixFormat(out format);
            var sampleFormat = SampleFormat.Read(format);
            client.Initialize(0, 0x00020000, 1_000_000, 0, format, 0); // Shared loopback, 100 ms buffer.
            var captureId = typeof(ICaptureClient).GUID;
            client.GetService(ref captureId, out var service);
            capture = (ICaptureClient)service;
            client.Start();
            started = true;
            Volatile.Write(ref _error, null);

            var analyzer = new SpectrumAnalyzer(sampleFormat.Rate);
            byte[] packet = [];
            var lastPacket = Environment.TickCount64;
            var checkDevice = lastPacket + 1500;
            while (!token.WaitHandle.WaitOne(25))
            {
                capture.GetNextPacketSize(out var next);
                var received = next > 0;
                while (next > 0)
                {
                    capture.GetBuffer(out var data, out var frames, out var flags, out _, out _);
                    try
                    {
                        var silent = (flags & 2) != 0;
                        var size = checked((int)frames * sampleFormat.Align);
                        if (packet.Length < size) packet = new byte[size];
                        if (!silent) Marshal.Copy(data, packet, 0, size);
                        for (int frame = 0; frame < frames; frame++)
                            analyzer.Add(silent ? 0 : sampleFormat.Mono(packet.AsSpan(frame * sampleFormat.Align)));
                    }
                    finally { capture.ReleaseBuffer(frames); }
                    capture.GetNextPacketSize(out next);
                }
                var now = Environment.TickCount64;
                if (received)
                {
                    lastPacket = now;
                    Volatile.Write(ref _spectrum, analyzer.Read());
                }
                else if (now - lastPacket > 180 && _spectrum is not null)
                {
                    analyzer.Clear();
                    Volatile.Write(ref _spectrum, null);
                }
                if (followDefault && now >= checkDevice)
                {
                    if (!IsDefaultOutput(enumerator, currentId)) return;
                    checkDevice = now + 1500;
                }
            }
        }
        finally
        {
            if (started)
            {
                try { client.Stop(); }
                catch (COMException) { }
            }
            if (format != 0) Marshal.FreeCoTaskMem(format);
            Release(capture);
            Release(client);
        }
    }

    private static bool IsDefaultOutput(IDeviceEnumerator enumerator, string currentId)
    {
        enumerator.GetDefaultAudioEndpoint(0, 1, out var device);
        try
        {
            device.GetId(out var id);
            return id == currentId;
        }
        finally { Release(device); }
    }

    private readonly record struct SampleFormat(int Rate, int Channels, int Align, int Bytes, bool Float)
    {
        public static SampleFormat Read(nint format)
        {
            var type = Marshal.ReadInt16(format);
            if (type == unchecked((short)0xfffe) && Marshal.ReadInt16(format, 16) >= 22) type = Marshal.ReadInt16(format, 24);
            var bytes = Marshal.ReadInt16(format, 14) / 8;
            var channels = Marshal.ReadInt16(format, 2);
            var align = Marshal.ReadInt16(format, 12);
            var rate = Marshal.ReadInt32(format, 4);
            if (channels <= 0 || rate <= 0 || align < channels * bytes ||
                !(type == 3 && bytes == 4 || type == 1 && bytes is >= 2 and <= 4))
                throw new NotSupportedException("The selected output has an unsupported audio format.");
            return new(rate, channels, align, bytes, type == 3);
        }

        public float Mono(ReadOnlySpan<byte> frame)
        {
            var sum = 0f;
            for (int channel = 0; channel < Channels; channel++)
            {
                var source = frame[(channel * Bytes)..];
                var sample = Bytes switch
                {
                    2 => BinaryPrimitives.ReadInt16LittleEndian(source) / 32768f,
                    3 => ((source[0] << 8) | (source[1] << 16) | (source[2] << 24)) / 2147483648f,
                    _ when Float => BinaryPrimitives.ReadSingleLittleEndian(source),
                    _ => BinaryPrimitives.ReadInt32LittleEndian(source) / 2147483648f
                };
                if (float.IsFinite(sample)) sum += sample;
            }
            return sum / Channels;
        }
    }

    private static void Release(object? value)
    {
        if (value is not null) Marshal.ReleaseComObject(value);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropertyValue
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Pointer;
    }

    [DllImport("ole32")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint mask, out IDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid iid, uint context, nint activation, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore(uint access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string result);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropertyValue value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        void Initialize(int shareMode, uint flags, long duration, long period, nint format, nint session);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int shareMode, nint format, out nint closest);
        void GetMixFormat(out nint format);
        void GetDevicePeriod(out long normal, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(nint handle);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICaptureClient
    {
        void GetBuffer(out nint data, out uint frames, out uint flags, out ulong devicePosition, out ulong clockPosition);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }
}

internal sealed class SpectrumAnalyzer(int sampleRate)
{
    private const int Size = 4096;
    private const int BandCount = 128;
    private readonly float[] _samples = new float[Size];
    private readonly double[] _real = new double[Size];
    private readonly double[] _imaginary = new double[Size];
    private readonly double[] _bands = new double[BandCount];
    private static readonly double[] Window = Enumerable.Range(0, Size)
        .Select(index => .5 - .5 * Math.Cos(2 * Math.PI * index / (Size - 1))).ToArray();
    private int _position;

    public void Add(float sample)
    {
        _samples[_position] = sample;
        _position = (_position + 1) & (Size - 1);
    }

    public void Clear() => Array.Clear(_samples);

    public string Read()
    {
        for (int index = 0, reverse = 0; index < Size; index++)
        {
            _real[reverse] = _samples[(_position + index) & (Size - 1)] * Window[index];
            _imaginary[reverse] = 0;
            var bit = Size >> 1;
            while ((reverse & bit) != 0) { reverse ^= bit; bit >>= 1; }
            reverse ^= bit;
        }
        for (int length = 2; length <= Size; length <<= 1)
        {
            var half = length >> 1;
            for (int point = 0; point < half; point++)
            {
                var angle = -2 * Math.PI * point / length;
                var cosine = Math.Cos(angle);
                var sine = Math.Sin(angle);
                for (int even = point; even < Size; even += length)
                {
                    var odd = even + half;
                    var real = _real[odd] * cosine - _imaginary[odd] * sine;
                    var imaginary = _real[odd] * sine + _imaginary[odd] * cosine;
                    _real[odd] = _real[even] - real;
                    _imaginary[odd] = _imaginary[even] - imaginary;
                    _real[even] += real;
                    _imaginary[even] += imaginary;
                }
            }
        }
        for (int band = 0; band < BandCount; band++)
        {
            var start = ToBin(Frequency(band));
            var end = Math.Min(Size / 2, Math.Max(start + 1, ToBin(Frequency(band + 1))));
            var peak = 0d;
            for (int bin = start; bin < end; bin++)
                peak = Math.Max(peak, _real[bin] * _real[bin] + _imaginary[bin] * _imaginary[bin]);
            _bands[band] = Math.Round(Math.Clamp(Math.Sqrt(peak) * (8d / Size), 0, 1), 4);
        }
        return JsonSerializer.Serialize(_bands);
    }

    private static double Frequency(int band)
        => band <= 20 ? 24 * band : 480 * Math.Pow(20000d / 480, (band - 20d) / (BandCount - 20));

    private int ToBin(double frequency) => Math.Clamp((int)Math.Ceiling(frequency * Size / sampleRate), 1, Size / 2 - 1);
}
