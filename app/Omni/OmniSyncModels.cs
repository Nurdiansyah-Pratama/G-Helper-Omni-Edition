using System.Text.Json.Serialization;

namespace GHelper.Omni
{
    public class MyAsusStateDto
    {
        [JsonPropertyName("fnLock")] public bool FnLock { get; set; }
        [JsonPropertyName("touchpadEnabled")] public bool TouchpadEnabled { get; set; } = true;
        [JsonPropertyName("kbdBacklightSleepMode")] public string KbdBacklightSleepMode { get; set; } = "battery_only";
        [JsonPropertyName("kbdBacklightTimeoutMinutes")] public int KbdBacklightTimeoutMinutes { get; set; } = 5;
        [JsonPropertyName("oledPixelRefresh")] public bool OledPixelRefresh { get; set; } = true;
        [JsonPropertyName("oledPixelShift")] public bool OledPixelShift { get; set; } = true;
        [JsonPropertyName("oledTaskbarAutohide")] public bool OledTaskbarAutohide { get; set; }
        [JsonPropertyName("oledTaskbarTransparency")] public bool OledTaskbarTransparency { get; set; } = true;
        [JsonPropertyName("oledFlickerFreeDimming")] public int OledFlickerFreeDimming { get; set; } = 100;
        [JsonPropertyName("visualMode")] public string VisualMode { get; set; } = "default";
        [JsonPropertyName("colorGamut")] public string ColorGamut { get; set; } = "native";
        [JsonPropertyName("tru2lifeEnabled")] public bool Tru2LifeEnabled { get; set; } = true;
        [JsonPropertyName("targetModeEnabled")] public bool TargetModeEnabled { get; set; }
        [JsonPropertyName("aiCameraMode")] public string AiCameraMode { get; set; } = "off";
        [JsonPropertyName("aiNoiseCancelingMic")] public string AiNoiseCancelingMic { get; set; } = "single_presenter";
        [JsonPropertyName("aiNoiseCancelingSpeaker")] public bool AiNoiseCancelingSpeaker { get; set; } = true;
        [JsonPropertyName("micMuted")] public bool MicMuted { get; set; }
        [JsonPropertyName("speakerMuted")] public bool SpeakerMuted { get; set; }
        [JsonPropertyName("audioInputDevice")] public string AudioInputDevice { get; set; } = "";
        [JsonPropertyName("audioOutputDevice")] public string AudioOutputDevice { get; set; } = "";
    }

    public class MyAsusPatchDto
    {
        [JsonPropertyName("fnLock")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? FnLock { get; set; }
        [JsonPropertyName("touchpadEnabled")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? TouchpadEnabled { get; set; }
        [JsonPropertyName("kbdBacklightSleepMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? KbdBacklightSleepMode { get; set; }
        [JsonPropertyName("kbdBacklightTimeoutMinutes")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? KbdBacklightTimeoutMinutes { get; set; }
        [JsonPropertyName("oledPixelRefresh")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? OledPixelRefresh { get; set; }
        [JsonPropertyName("oledTaskbarAutohide")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? OledTaskbarAutohide { get; set; }
        [JsonPropertyName("oledTaskbarTransparency")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? OledTaskbarTransparency { get; set; }
        [JsonPropertyName("oledFlickerFreeDimming")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? OledFlickerFreeDimming { get; set; }
        [JsonPropertyName("visualMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? VisualMode { get; set; }
        [JsonPropertyName("colorGamut")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ColorGamut { get; set; }
        [JsonPropertyName("tru2lifeEnabled")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Tru2LifeEnabled { get; set; }
        [JsonPropertyName("targetModeEnabled")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? TargetModeEnabled { get; set; }
        [JsonPropertyName("aiCameraMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? AiCameraMode { get; set; }
        [JsonPropertyName("micMuted")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? MicMuted { get; set; }
        [JsonPropertyName("speakerMuted")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? SpeakerMuted { get; set; }
        [JsonPropertyName("audioInputDevice")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? AudioInputDevice { get; set; }
        [JsonPropertyName("audioOutputDevice")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? AudioOutputDevice { get; set; }
    }

    public class PcBoostStateDto
    {
        [JsonPropertyName("ramBeforePct")] public int RamBeforePct { get; set; }
        [JsonPropertyName("ramAfterPct")] public int RamAfterPct { get; set; }
        [JsonPropertyName("ramFreedMb")] public long RamFreedMb { get; set; }
        [JsonPropertyName("tempCleanedMb")] public double TempCleanedMb { get; set; }
        [JsonPropertyName("tempFilesDeleted")] public int TempFilesDeleted { get; set; }
        [JsonPropertyName("trimmedProcesses")] public int TrimmedProcesses { get; set; }
        [JsonPropertyName("pcManagerInstalled")] public bool PcManagerInstalled { get; set; }
        [JsonPropertyName("pcManagerRunning")] public bool PcManagerRunning { get; set; }
        [JsonPropertyName("triggeredBy")] public string TriggeredBy { get; set; } = "ghelper";
        [JsonPropertyName("boostedAt")] public string BoostedAt { get; set; } = "";
        [JsonPropertyName("message")] public string Message { get; set; } = "";
    }

    public class UnifiedSyncStateDto
    {
        [JsonPropertyName("revision")] public long Revision { get; set; }
        [JsonPropertyName("source")] public string Source { get; set; } = "ghelper";
        [JsonPropertyName("controlMode")] public string ControlMode { get; set; } = "auto";
        [JsonPropertyName("fanMode")] public string FanMode { get; set; } = "standard";
        [JsonPropertyName("batteryMode")] public string BatteryMode { get; set; } = "balanced";
        [JsonPropertyName("batteryLimit")] public int BatteryLimit { get; set; } = 80;
        [JsonPropertyName("refreshRateHz")] public int RefreshRateHz { get; set; } = 120;
        [JsonPropertyName("autoRefreshRate")] public bool AutoRefreshRate { get; set; } = true;
        [JsonPropertyName("awakeEnabled")] public bool AwakeEnabled { get; set; }
        [JsonPropertyName("aiCameraRunning")] public bool AiCameraRunning { get; set; }
        [JsonPropertyName("myasus")] public MyAsusStateDto MyAsus { get; set; } = new();
        [JsonPropertyName("lastBoost")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PcBoostStateDto? LastBoost { get; set; }
        [JsonPropertyName("updatedAt")] public string UpdatedAt { get; set; } = "";
    }

    public class UnifiedSyncPatchDto
    {
        [JsonPropertyName("source")] public string Source { get; set; } = "ghelper";
        [JsonPropertyName("revision")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? Revision { get; set; }
        [JsonPropertyName("controlMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ControlMode { get; set; }
        [JsonPropertyName("fanMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? FanMode { get; set; }
        [JsonPropertyName("batteryMode")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? BatteryMode { get; set; }
        [JsonPropertyName("batteryLimit")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? BatteryLimit { get; set; }
        [JsonPropertyName("refreshRateHz")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? RefreshRateHz { get; set; }
        [JsonPropertyName("autoRefreshRate")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? AutoRefreshRate { get; set; }
        [JsonPropertyName("awakeEnabled")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? AwakeEnabled { get; set; }
        [JsonPropertyName("myasus")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MyAsusPatchDto? MyAsus { get; set; }
        [JsonPropertyName("lastBoost")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PcBoostStateDto? LastBoost { get; set; }
    }
}
