namespace Translate4Me.Core;

public enum RecognitionEngine { Windows, Whisper, Compare }
public enum WhisperModel { Base, Small, Medium, LargeV3 }

public sealed record RecognitionPreferences
{
    public RecognitionEngine Engine { get; init; } = RecognitionEngine.Windows;
    public WhisperModel Model { get; init; } = WhisperModel.Medium;
    public bool UseGpu { get; init; } = true;
    public int GpuDevice { get; init; }
    public bool KeepWhisperLoaded { get; init; }

    public RecognitionPreferences Validated() => this with
    {
        Engine = Enum.IsDefined(Engine) ? Engine : RecognitionEngine.Windows,
        Model = Enum.IsDefined(Model) ? Model : WhisperModel.Medium,
        GpuDevice = Math.Clamp(GpuDevice, 0, 15)
    };
}
