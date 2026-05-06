using System.Runtime.InteropServices;
using FFmpeg.AutoGen;
using RecMaster.Models;

namespace RecMaster.Core;

/// <summary>
/// Encodes BGRA32 video frames + PCM audio into an MP4 file via FFmpeg.
/// H.264 video, AAC audio, faststart for immediate playback.
/// </summary>
public sealed unsafe class FFmpegEncoder : IDisposable
{
    private AVFormatContext* _fmtCtx;
    private AVCodecContext* _videoCtx;
    private AVCodecContext* _audioCtx;
    private AVStream* _videoStream;
    private AVStream* _audioStream;
    private AVFrame* _videoFrame;
    private AVFrame* _audioFrame;
    private SwsContext* _swsCtx;
    private SwrContext* _swrCtx;
    private int _width, _height, _fps;
    private int _audioInputSampleRate = 48000;
    private bool _audioInputIsFloat = true;
    private long _videoFrameIndex;
    private long _audioSampleIndex;
    private bool _disposed;

    public static void SetFFmpegPath(string path) =>
        ffmpeg.RootPath = path;

    public void Initialize(string outputPath, int width, int height, int fps,
        int videoBitrate, VideoQuality quality,
        int audioInputSampleRate = 48000, bool audioInputIsFloat = true)
    {
        _width = width;
        _height = height;
        _fps = fps;
        _audioInputSampleRate = audioInputSampleRate;
        _audioInputIsFloat = audioInputIsFloat;

        AVFormatContext* fmtCtx = null;
        ffmpeg.avformat_alloc_output_context2(&fmtCtx, null, null, outputPath).ThrowOnError();
        _fmtCtx = fmtCtx;

        InitVideoStream(videoBitrate, quality);
        InitAudioStream();

        if ((_fmtCtx->oformat->flags & ffmpeg.AVFMT_NOFILE) == 0)
            ffmpeg.avio_open(&_fmtCtx->pb, outputPath, ffmpeg.AVIO_FLAG_WRITE).ThrowOnError();

        AVDictionary* opts = null;
        ffmpeg.av_dict_set(&opts, "movflags", "faststart", 0);
        ffmpeg.avformat_write_header(_fmtCtx, &opts).ThrowOnError();
    }

    private void InitVideoStream(int bitrate, VideoQuality quality)
    {
        var codec = ffmpeg.avcodec_find_encoder(AVCodecID.AV_CODEC_ID_H264);
        _videoStream = ffmpeg.avformat_new_stream(_fmtCtx, codec);
        _videoCtx = ffmpeg.avcodec_alloc_context3(codec);

        _videoCtx->width = _width;
        _videoCtx->height = _height;
        _videoCtx->time_base = new AVRational { num = 1, den = _fps };
        _videoCtx->framerate = new AVRational { num = _fps, den = 1 };
        _videoCtx->pix_fmt = AVPixelFormat.AV_PIX_FMT_YUV420P;
        _videoCtx->bit_rate = bitrate;
        _videoCtx->gop_size = _fps * 2;

        if ((_fmtCtx->oformat->flags & ffmpeg.AVFMT_GLOBALHEADER) != 0)
            _videoCtx->flags |= ffmpeg.AV_CODEC_FLAG_GLOBAL_HEADER;

        var preset = quality switch
        {
            VideoQuality.Lossless => "lossless",
            VideoQuality.High     => "fast",
            VideoQuality.Medium   => "medium",
            _                     => "veryfast"
        };

        AVDictionary* opts = null;
        ffmpeg.av_dict_set(&opts, "preset", preset, 0);
        ffmpeg.av_dict_set(&opts, "tune", "zerolatency", 0);
        ffmpeg.avcodec_open2(_videoCtx, codec, &opts).ThrowOnError();
        ffmpeg.avcodec_parameters_from_context(_videoStream->codecpar, _videoCtx);
        _videoStream->time_base = _videoCtx->time_base;

        _videoFrame = ffmpeg.av_frame_alloc();
        _videoFrame->format = (int)AVPixelFormat.AV_PIX_FMT_YUV420P;
        _videoFrame->width = _width;
        _videoFrame->height = _height;
        ffmpeg.av_frame_get_buffer(_videoFrame, 0).ThrowOnError();

        _swsCtx = ffmpeg.sws_getContext(
            _width, _height, AVPixelFormat.AV_PIX_FMT_BGRA,
            _width, _height, AVPixelFormat.AV_PIX_FMT_YUV420P,
            ffmpeg.SWS_BILINEAR, null, null, null);
    }

    private void InitAudioStream()
    {
        var codec = ffmpeg.avcodec_find_encoder(AVCodecID.AV_CODEC_ID_AAC);
        _audioStream = ffmpeg.avformat_new_stream(_fmtCtx, codec);
        _audioCtx = ffmpeg.avcodec_alloc_context3(codec);

        // Use new channel layout API (FFmpeg 5.1+)
        AVChannelLayout stereoLayout;
        ffmpeg.av_channel_layout_default(&stereoLayout, 2);

        _audioCtx->sample_rate = 44100;
        _audioCtx->ch_layout = stereoLayout;
        _audioCtx->sample_fmt = AVSampleFormat.AV_SAMPLE_FMT_FLTP;
        _audioCtx->bit_rate = 192_000;
        _audioCtx->time_base = new AVRational { num = 1, den = 44100 };

        if ((_fmtCtx->oformat->flags & ffmpeg.AVFMT_GLOBALHEADER) != 0)
            _audioCtx->flags |= ffmpeg.AV_CODEC_FLAG_GLOBAL_HEADER;

        ffmpeg.avcodec_open2(_audioCtx, codec, null).ThrowOnError();
        ffmpeg.avcodec_parameters_from_context(_audioStream->codecpar, _audioCtx);
        _audioStream->time_base = _audioCtx->time_base;

        _audioFrame = ffmpeg.av_frame_alloc();
        _audioFrame->format = (int)AVSampleFormat.AV_SAMPLE_FMT_FLTP;
        _audioFrame->ch_layout = stereoLayout;
        _audioFrame->nb_samples = _audioCtx->frame_size > 0 ? _audioCtx->frame_size : 1024;
        _audioFrame->sample_rate = 44100;
        ffmpeg.av_frame_get_buffer(_audioFrame, 0).ThrowOnError();

        AVChannelLayout inLayout;
        ffmpeg.av_channel_layout_default(&inLayout, 2);

        var inputFmt = _audioInputIsFloat
            ? AVSampleFormat.AV_SAMPLE_FMT_FLT   // WasapiLoopbackCapture → IEEE Float 32-bit interleaved
            : AVSampleFormat.AV_SAMPLE_FMT_S16;   // fallback for int16 mic capture

        SwrContext* swr = null;
        ffmpeg.swr_alloc_set_opts2(&swr,
            &stereoLayout, AVSampleFormat.AV_SAMPLE_FMT_FLTP, 44100,
            &inLayout,     inputFmt,               _audioInputSampleRate,
            0, null).ThrowOnError();
        ffmpeg.swr_init(swr).ThrowOnError();
        _swrCtx = swr;
    }

    public void EncodeVideoFrame(byte[] bgraData)
    {
        fixed (byte* src = bgraData)
        {
            // sws_scale takes byte*[] and int[] in FFmpeg.AutoGen 6.x
            byte*[] srcSlice = { src, null, null, null };
            int[] srcStride = { _width * 4, 0, 0, 0 };
            ffmpeg.sws_scale(_swsCtx, srcSlice, srcStride, 0, _height,
                _videoFrame->data, _videoFrame->linesize);
        }
        _videoFrame->pts = _videoFrameIndex++;
        SendFrame(_videoCtx, _videoStream, _videoFrame);
    }

    public void EncodeAudioSamples(byte[] pcmData, int byteCount)
    {
        // float32 stereo = 8 bytes/frame; int16 stereo = 4 bytes/frame
        int bytesPerFrame = _audioInputIsFloat ? 8 : 4;
        int sampleCount = byteCount / bytesPerFrame;
        var pcmS16 = pcmData; // keep variable name for the fixed block below
        fixed (byte* src = pcmS16)
        {
            byte*[] inData = { src, null, null, null };
            // swr_convert takes byte** — use fixed on the frame data array
            var outDataArr = _audioFrame->data.ToArray();
            fixed (byte** outPtr = outDataArr)
            fixed (byte** inPtr = inData)
                ffmpeg.swr_convert(_swrCtx,
                    outPtr, _audioFrame->nb_samples,
                    inPtr, sampleCount);
        }
        _audioFrame->pts = _audioSampleIndex;
        _audioSampleIndex += _audioFrame->nb_samples;
        SendFrame(_audioCtx, _audioStream, _audioFrame);
    }

    private void SendFrame(AVCodecContext* ctx, AVStream* stream, AVFrame* frame)
    {
        ffmpeg.avcodec_send_frame(ctx, frame);
        AVPacket* pkt = ffmpeg.av_packet_alloc();
        try
        {
            while (ffmpeg.avcodec_receive_packet(ctx, pkt) == 0)
            {
                ffmpeg.av_packet_rescale_ts(pkt, ctx->time_base, stream->time_base);
                pkt->stream_index = stream->index;
                ffmpeg.av_interleaved_write_frame(_fmtCtx, pkt);
                ffmpeg.av_packet_unref(pkt);
            }
        }
        finally { ffmpeg.av_packet_free(&pkt); }
    }

    public void FinalizeOutput()
    {
        SendFrame(_videoCtx, _videoStream, null);
        SendFrame(_audioCtx, _audioStream, null);
        ffmpeg.av_write_trailer(_fmtCtx);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_swsCtx != null) ffmpeg.sws_freeContext(_swsCtx);
        if (_swrCtx != null) { var s = _swrCtx; ffmpeg.swr_free(&s); }
        if (_videoFrame != null) { var f = _videoFrame; ffmpeg.av_frame_free(&f); }
        if (_audioFrame != null) { var f = _audioFrame; ffmpeg.av_frame_free(&f); }
        if (_videoCtx != null) { var c = _videoCtx; ffmpeg.avcodec_free_context(&c); }
        if (_audioCtx != null) { var c = _audioCtx; ffmpeg.avcodec_free_context(&c); }
        if (_fmtCtx != null)
        {
            if ((_fmtCtx->oformat->flags & ffmpeg.AVFMT_NOFILE) == 0)
                ffmpeg.avio_closep(&_fmtCtx->pb);
            var f = _fmtCtx;
            ffmpeg.avformat_free_context(f);
        }
    }
}

internal static class FFmpegExtensions
{
    public static int ThrowOnError(this int result)
    {
        if (result < 0)
        {
            var buf = new byte[1024];
            unsafe { fixed (byte* b = buf) ffmpeg.av_strerror(result, b, (ulong)buf.Length); }
            throw new InvalidOperationException(
                $"FFmpeg error {result}: {System.Text.Encoding.UTF8.GetString(buf).TrimEnd('\0')}");
        }
        return result;
    }
}
