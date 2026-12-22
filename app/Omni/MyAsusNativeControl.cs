using GHelper.Display;
using GHelper.Helpers;
using GHelper.Input;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace GHelper.Omni
{
    public static class MyAsusNativeControl
    {
        private const string CustomizationIniPath = @"C:\ProgramData\ASUS\ASUS System Control Interface\ASUSOptimization\Customization.ini";

        // Win32 SHAppBarMessage for Windows Taskbar Auto-Hide
        private const uint ABM_GETSTATE = 0x00000004;
        private const uint ABM_SETSTATE = 0x0000000A;
        private const int ABS_AUTOHIDE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [DllImport("shell32.dll")]
        private static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int SW_RESTORE = 9;

        private const uint SPI_SETSCREENSAVEACTIVE = 0x0011;
        private const uint SPI_SETSCREENSAVETIMEOUT = 0x000F;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        /* ======================== Touchpad ======================== */

        public static bool IsTouchpadEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad\Status", false);
                return key?.GetValue("Enabled")?.ToString() != "0";
            }
            catch { return true; }
        }

        public static bool SetTouchpadEnabled(bool desired)
        {
            if (IsTouchpadEnabled() == desired) return desired;
            try
            {
                if (AppConfig.IsROG())
                {
                    USB.AsusHid.WriteInput([USB.AsusHid.INPUT_ID, 0xF4, 0x6B], "USB Touchpad");
                }
                else
                {
                    KeyboardHook.KeyKeyKeyPress(Keys.LWin, Keys.LControlKey, Keys.F24, 50, 50);
                }
                Thread.Sleep(180);
            }
            catch (Exception ex) { Logger.WriteLine("SetTouchpadEnabled: " + ex.Message); }
            return IsTouchpadEnabled();
        }

        /* ======================== Fn-Lock ======================== */

        public static bool IsFnLocked() => AppConfig.Is("fn_lock");

        public static void SetFnLock(bool locked)
        {
            AppConfig.Set("fn_lock", locked ? 1 : 0);
            if (InputDispatcher.IsHardwareFnLock())
                InputDispatcher.HardwareFnLock(locked);
            else
                Program.settingsForm?.BeginInvoke(() => Program.inputDispatcher?.RegisterKeys());
            Program.settingsForm?.BeginInvoke(() => Program.settingsForm.VisualiseFnLock());
        }

        /* ======================== Keyboard Backlight Sleep ======================== */

        public static (string Mode, int Minutes) GetKeyboardBacklightSleep()
        {
            int bat = AppConfig.Get("keyboard_timeout", 0);
            int ac = AppConfig.Get("keyboard_ac_timeout", 0);
            if (bat <= 0 && ac <= 0) return ("never", 5);
            if (ac > 0) return ("ac_and_battery", Math.Clamp((Math.Max(bat, ac) + 59) / 60, 1, 60));
            return ("battery_only", Math.Clamp((bat + 59) / 60, 1, 60));
        }

        public static void SetKeyboardBacklightSleep(string mode, int minutes)
        {
            int mins = Math.Clamp(minutes, 1, 60);
            int secs = mins * 60;
            switch ((mode ?? "").Trim().ToLowerInvariant())
            {
                case "never":
                case "do_nothing":
                    AppConfig.Set("keyboard_timeout", 0);
                    AppConfig.Set("keyboard_ac_timeout", 0);
                    break;
                case "ac_and_battery":
                    AppConfig.Set("keyboard_timeout", secs);
                    AppConfig.Set("keyboard_ac_timeout", secs);
                    break;
                default:
                    AppConfig.Set("keyboard_timeout", secs);
                    AppConfig.Set("keyboard_ac_timeout", 0);
                    break;
            }
            Program.inputDispatcher?.InitBacklightTimer();
        }

        /* ======================== OLED Care ======================== */

        public static bool IsTaskbarAutohide()
        {
            var abd = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
            var state = SHAppBarMessage(ABM_GETSTATE, ref abd).ToInt64();
            return (state & ABS_AUTOHIDE) != 0;
        }

        public static void SetTaskbarAutohide(bool enable)
        {
            var abd = new APPBARDATA
            {
                cbSize = (uint)Marshal.SizeOf<APPBARDATA>(),
                lParam = (IntPtr)(enable ? ABS_AUTOHIDE : 0)
            };
            SHAppBarMessage(ABM_SETSTATE, ref abd);
        }

        public static bool IsTaskbarTransparency()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
                var val = key?.GetValue("EnableTransparency");
                return val == null || Convert.ToInt32(val) != 0;
            }
            catch { return true; }
        }

        public static void SetTaskbarTransparency(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                key?.SetValue("EnableTransparency", enable ? 1 : 0, RegistryValueKind.DWord);
                SendMessageTimeout(new IntPtr(0xFFFF), WM_SETTINGCHANGE, UIntPtr.Zero, "ImmersiveColorSet", SMTO_ABORTIFHUNG, 500, out _);
            }
            catch (Exception ex) { Logger.WriteLine("SetTaskbarTransparency: " + ex.Message); }
        }

        public static string? FindOledScreensaverPath()
        {
            try
            {
                const string repo = @"C:\Windows\System32\DriverStore\FileRepository";
                if (Directory.Exists(repo))
                {
                    foreach (var dir in Directory.GetDirectories(repo, "asusoledcare.inf_*"))
                    {
                        string scr = Path.Combine(dir, "OLED Care Screensaver.scr");
                        if (File.Exists(scr)) return scr;
                    }
                }
            }
            catch { }
            string fallback = @"C:\Windows\System32\Mystify.scr";
            return File.Exists(fallback) ? fallback : null;
        }

        public static bool IsOledPixelRefreshEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false);
                var active = key?.GetValue("ScreenSaveActive")?.ToString() == "1";
                var scr = key?.GetValue("SCRNSAVE.EXE")?.ToString() ?? "";
                if (active && !string.IsNullOrWhiteSpace(scr)) return true;
            }
            catch { }
            return ReadCustomizationIniValue("ASUSOLEDCare", "value") == "1";
        }

        public static void SetOledPixelRefresh(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop");
                if (enable)
                {
                    var scr = FindOledScreensaverPath();
                    if (!string.IsNullOrEmpty(scr)) key?.SetValue("SCRNSAVE.EXE", scr, RegistryValueKind.String);
                    key?.SetValue("ScreenSaveActive", "1", RegistryValueKind.String);
                    key?.SetValue("ScreenSaveTimeOut", "1800", RegistryValueKind.String);
                }
                else
                {
                    key?.SetValue("ScreenSaveActive", "0", RegistryValueKind.String);
                }
                SystemParametersInfo(SPI_SETSCREENSAVEACTIVE, enable ? 1u : 0u, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
                if (enable) SystemParametersInfo(SPI_SETSCREENSAVETIMEOUT, 1800u, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
            catch (Exception ex) { Logger.WriteLine("SetOledPixelRefresh: " + ex.Message); }
        }

        /* ======================== Tru2Life (Verified Intel IGCL via AsusSplendid.exe 3/4) ======================== */

        public static string? FindAsusSplendidExe()
        {
            try
            {
                const string repo = @"C:\Windows\System32\DriverStore\FileRepository";
                if (Directory.Exists(repo))
                {
                    foreach (var dir in Directory.GetDirectories(repo, "asussci2.inf_*"))
                    {
                        string exe = Path.Combine(dir, "ASUSOptimization", "AsusSplendid.exe");
                        if (File.Exists(exe)) return exe;
                    }
                }
            }
            catch { }
            return null;
        }

        public static bool IsTru2LifeEnabled()
        {
            int stored = AppConfig.Get("omni_tru2life", -1);
            if (stored >= 0) return stored == 1;
            return ReadCustomizationIniValue("Tru2Life", "value") != "0";
        }

        public static void SetTru2LifeEnabled(bool enable)
        {
            AppConfig.Set("omni_tru2life", enable ? 1 : 0);
            Task.Run(() =>
            {
                try
                {
                    var exe = FindAsusSplendidExe();
                    if (string.IsNullOrEmpty(exe)) return;
                    var psi = new ProcessStartInfo(exe, enable ? "3 0" : "4 0")
                    {
                        WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    };
                    using var p = Process.Start(psi);
                    p?.WaitForExit(4000);
                }
                catch (Exception ex) { Logger.WriteLine("SetTru2LifeEnabled: " + ex.Message); }
            });
        }

        /* ======================== AI Studio Camera ======================== */

        public static string? FindAiStudioCameraExe()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                Path.Combine(profile, ".gemini", "antigravity", "scratch", "ai-studio-camera-native", "dist", "AI_Studio_Camera.exe"),
                Path.Combine(local, "Programs", "AI_Studio_Camera", "AI_Studio_Camera.exe"),
                @"D:\Github\AI-Studio-Camera\dist\AI_Studio_Camera.exe",
                Path.Combine(profile, "Desktop", "AI_Studio_Camera.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsAiStudioCameraRunning()
        {
            Process[]? procs = null;
            try
            {
                procs = Process.GetProcessesByName("AI_Studio_Camera");
                foreach (var p in procs)
                {
                    try
                    {
                        if (!p.HasExited) return true;
                    }
                    catch
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (procs != null)
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
        }

        private static bool FocusExistingAiStudioCamera()
        {
            Process[]? procs = null;
            try
            {
                procs = Process.GetProcessesByName("AI_Studio_Camera");
                foreach (var p in procs)
                {
                    try
                    {
                        if (p.HasExited) continue;
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(p.MainWindowHandle);
                        }
                        return true;
                    }
                    catch { }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (procs != null)
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
        }

        public static bool LaunchAiStudioCamera()
        {
            if (FocusExistingAiStudioCamera())
            {
                OmniSyncBridge.RefreshAiCameraStatusNow(forcePushToOmni: true);
                return true;
            }

            var exe = FindAiStudioCameraExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                var proc = Process.Start(new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                    UseShellExecute = false,
                });
                if (proc != null)
                {
                    try
                    {
                        proc.EnableRaisingEvents = true;
                        proc.Exited += (_, _) =>
                        {
                            try { proc.Dispose(); } catch { }
                            Task.Delay(150).ContinueWith(_ =>
                                OmniSyncBridge.RefreshAiCameraStatusNow(forcePushToOmni: true));
                        };
                    }
                    catch
                    {
                        try { proc.Dispose(); } catch { }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                Logger.WriteLine("LaunchAiStudioCamera: " + ex.Message);
                return false;
            }
        }

        public static string GetAiCameraMode()
        {
            try
            {
                var exe = FindAiStudioCameraExe();
                if (string.IsNullOrEmpty(exe)) return "off";
                var cfgPath = Path.Combine(Path.GetDirectoryName(exe) ?? "", "config.json");
                if (!File.Exists(cfgPath)) return "off";
                using var doc = JsonDocument.Parse(File.ReadAllText(cfgPath));
                var root = doc.RootElement;
                if (root.TryGetProperty("bg_mode", out var bg) && bg.GetString() == "blur") return "blur";
                if (root.TryGetProperty("portrait_light", out var pl) && pl.GetBoolean()) return "lighting";
                if (root.TryGetProperty("auto_frame", out var af) && af.GetBoolean()) return "motion_tracking";
            }
            catch { }
            return "off";
        }

        public static void SetAiCameraMode(string mode)
        {
            string norm = (mode ?? "off").Trim().ToLowerInvariant();
            try
            {
                var exe = FindAiStudioCameraExe();
                if (string.IsNullOrEmpty(exe)) return;
                var cfgPath = Path.Combine(Path.GetDirectoryName(exe) ?? "", "config.json");
                if (!File.Exists(cfgPath)) return;
                var map = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(cfgPath));
                if (map == null) return;
                map["portrait_light"] = norm == "lighting";
                if (norm == "lighting") map["light_strength"] = 0.55;
                map["bg_mode"] = norm == "blur" ? "blur" : "none";
                map["auto_frame"] = norm == "motion_tracking";
                File.WriteAllText(cfgPath, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) { Logger.WriteLine("SetAiCameraMode: " + ex.Message); }
        }

        /* ======================== Audio Devices & MyASUS Audio Mirror ======================== */

        public static List<string> ListAudioInputDevices()
        {
            var list = new List<string>();
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                    list.Add(dev.FriendlyName);
            }
            catch { }
            return list;
        }

        public static List<string> ListAudioOutputDevices()
        {
            var list = new List<string>();
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                    list.Add(dev.FriendlyName);
            }
            catch { }
            return list;
        }

        public static string GetDefaultAudioDeviceName(DataFlow flow)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                return enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia).FriendlyName;
            }
            catch { return ""; }
        }

        public static void SetMicMuted(bool mute)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                foreach (var role in new[] { Role.Communications, Role.Console, Role.Multimedia })
                {
                    try { enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, role).AudioEndpointVolume.Mute = mute; } catch { }
                }
            }
            catch { }
        }

        public static void SetSpeakerMuted(bool mute)
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).AudioEndpointVolume.Mute = mute;
            }
            catch { }
        }

        public static string GetMyAsusAiNoiseCancelingMic()
        {
            return ReadCustomizationIniValue("AINoiseCancelingMicrophone", "value") switch
            {
                "0" => "off",
                "1" => "single_presenter",
                "2" => "multi_presenter",
                "3" => "basic",
                _ => "single_presenter",
            };
        }

        public static bool GetMyAsusAiNoiseCancelingSpeaker()
        {
            return ReadCustomizationIniValue("AINoiseCancelingSpeaker", "value") != "0";
        }

        public static void OpenMyAsusApp()
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", @"shell:AppsFolder\B9ECED6F.ASUSPCAssistant_qmba6cd70vzyy!App")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { Logger.WriteLine("OpenMyAsusApp: " + ex.Message); }
        }

        /* ======================== Visual / Gamut String Mappers ======================== */

        public static string VisualEnumToString(int visual)
        {
            return visual switch
            {
                2 or 13 => "vivid",
                6 => "manual",
                7 or 17 => "eyecare",
                210 or 212 => "ereading",
                _ => "default",
            };
        }

        public static SplendidCommand StringToVisualEnum(string mode)
        {
            bool vivo = AppConfig.IsVivoZenPro();
            return (mode ?? "default").Trim().ToLowerInvariant() switch
            {
                "vivid" => vivo ? SplendidCommand.VivoVivid : SplendidCommand.Vivid,
                "manual" => SplendidCommand.VivoManual,
                "eyecare" => vivo ? SplendidCommand.VivoEycare : SplendidCommand.Eyecare,
                "ereading" or "e-reading" => SplendidCommand.EReading,
                _ => vivo ? SplendidCommand.VivoNormal : SplendidCommand.Default,
            };
        }

        public static string GamutEnumToString(int gamut)
        {
            return gamut switch
            {
                1 or 51 => "srgb",
                3 or 53 => "dcip3",
                4 or 54 => "displayp3",
                _ => "native",
            };
        }

        public static int StringToGamutEnum(string gamut)
        {
            bool vivo = AppConfig.IsVivoZenPro();
            return (gamut ?? "native").Trim().ToLowerInvariant() switch
            {
                "srgb" => (int)(vivo ? SplendidGamut.VivoSRGB : SplendidGamut.sRGB),
                "dcip3" or "dci-p3" => (int)(vivo ? SplendidGamut.VivoDCIP3 : SplendidGamut.DCIP3),
                "displayp3" or "display-p3" => (int)(vivo ? SplendidGamut.ViviDisplayP3 : SplendidGamut.DisplayP3),
                _ => (int)(vivo ? SplendidGamut.VivoNative : SplendidGamut.Native),
            };
        }

        /* ======================== Read-Only INI Helper ======================== */

        private static string? ReadCustomizationIniValue(string sectionName, string keyName)
        {
            try
            {
                if (!File.Exists(CustomizationIniPath)) return null;
                bool inSec = false;
                foreach (var raw in File.ReadLines(CustomizationIniPath))
                {
                    var line = raw.Trim();
                    if (line.StartsWith('[') && line.EndsWith(']'))
                    {
                        inSec = line[1..^1].Equals(sectionName, StringComparison.OrdinalIgnoreCase);
                    }
                    else if (inSec)
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0 && line[..eq].Trim().Equals(keyName, StringComparison.OrdinalIgnoreCase))
                        {
                            return line[(eq + 1)..].Trim().Trim('"');
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static MyAsusStateDto BuildSnapshot()
        {
            var (kbdMode, kbdMins) = GetKeyboardBacklightSleep();
            return new MyAsusStateDto
            {
                FnLock = IsFnLocked(),
                TouchpadEnabled = IsTouchpadEnabled(),
                KbdBacklightSleepMode = kbdMode,
                KbdBacklightTimeoutMinutes = kbdMins,
                OledPixelRefresh = IsOledPixelRefreshEnabled(),
                OledPixelShift = true,
                OledTaskbarAutohide = IsTaskbarAutohide(),
                OledTaskbarTransparency = IsTaskbarTransparency(),
                OledFlickerFreeDimming = Math.Clamp(VisualControl.GetBrightness(), 0, 100),
                VisualMode = VisualEnumToString(AppConfig.Get("visual", (int)VisualControl.GetDefaultVisualMode())),
                ColorGamut = GamutEnumToString(AppConfig.Get("gamut", (int)VisualControl.GetDefaultGamut())),
                Tru2LifeEnabled = IsTru2LifeEnabled(),
                TargetModeEnabled = TargetModeOverlay.IsEnabled,
                AiCameraMode = GetAiCameraMode(),
                AiNoiseCancelingMic = GetMyAsusAiNoiseCancelingMic(),
                AiNoiseCancelingSpeaker = GetMyAsusAiNoiseCancelingSpeaker(),
                MicMuted = Audio.IsMicMuted(),
                SpeakerMuted = Audio.IsMuted(),
                AudioInputDevice = GetDefaultAudioDeviceName(DataFlow.Capture),
                AudioOutputDevice = GetDefaultAudioDeviceName(DataFlow.Render),
            };
        }
    }
}
