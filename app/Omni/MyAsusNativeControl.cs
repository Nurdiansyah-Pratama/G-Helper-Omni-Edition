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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_SET_QUOTA = 0x0100;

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
            if (NativeRustCore.TryScanTrackedApps(out uint mask))
                return (mask & NativeRustCore.FlagAiCamera) != 0;
            return IsProcessRunningAny("AI_Studio_Camera");
        }

        private static bool FocusExistingAiStudioCamera()
        {
            if (NativeRustCore.IsAvailable)
                return NativeRustCore.TryFocusProcessWindow("ai_studio_camera");
            return FocusProcessWindowAny("AI_Studio_Camera");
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

        /* ======================== Microsoft PC Manager & Native PC Boost ======================== */

        public static bool IsPcManagerInstalled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\ms-pcmanager", false);
                if (key != null) return true;
            }
            catch { }
            return IsPcManagerRunning();
        }

        public static bool IsPcManagerRunning()
        {
            if (NativeRustCore.TryScanTrackedApps(out uint mask))
                return (mask & NativeRustCore.FlagPcManager) != 0;
            return IsProcessRunningAny("MSPCManager", "MSPCManagerService", "MSPCManagerCore");
        }

        public static bool OpenPcManager()
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", @"shell:AppsFolder\Microsoft.MicrosoftPCManager_8wekyb3d8bbwe!App")
                {
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                try
                {
                    Process.Start(new ProcessStartInfo("ms-pcmanager:") { UseShellExecute = true });
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("OpenPcManager: " + ex.Message);
                    return false;
                }
            }
        }

        public static (int UsedPct, long AvailableMb) GetMemoryUsage()
        {
            if (NativeRustCore.TryGetMemoryInfo(out var info))
            {
                return (info.UsedPct, info.AvailableMb);
            }
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
            {
                return ((int)Math.Clamp(mem.dwMemoryLoad, 0, 100), (long)(mem.ullAvailPhys / (1024UL * 1024UL)));
            }
            return (0, 0);
        }

        public static (double Mb, int Files) GetTempJunkStats()
        {
            if (NativeRustCore.TryScanTempStats(out var st))
            {
                return (Math.Round(st.TotalBytes / (1024.0 * 1024.0), 1), st.FileCount);
            }
            long bytes = 0;
            int files = 0;
            try
            {
                var tempDir = Path.GetTempPath();
                if (Directory.Exists(tempDir))
                {
                    foreach (var f in Directory.EnumerateFiles(tempDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        try { bytes += new FileInfo(f).Length; files++; } catch { }
                    }
                    foreach (var d in Directory.EnumerateDirectories(tempDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        try
                        {
                            int count = 0;
                            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.TopDirectoryOnly))
                            {
                                try { bytes += new FileInfo(f).Length; files++; } catch { }
                                if (++count >= 80) break;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return (Math.Round(bytes / (1024.0 * 1024.0), 1), files);
        }

        private static readonly HashSet<string> BoostExcluded = new(StringComparer.OrdinalIgnoreCase)
        {
            "idle", "system", "registry", "memory compression", "secure system",
            "csrss", "smss", "wininit", "services", "lsass", "winlogon",
            "fontdrvhost", "dwm", "explorer", "msmpeng", "securityhealthservice",
            "vmmem", "vmmemwsl", "com.docker.backend", "ghelper",
            "omni-assistant-rust", "omni assistant", "ai_studio_camera",
            "mspcmanager", "mspcmanagercore", "mspcmanagerservice"
        };

        public static PcBoostStateDto RunPcBoost(string triggeredBy = "ghelper")
        {
            if (NativeRustCore.TryRunPcBoost(out var rr))
            {
                bool pcmInst = IsPcManagerInstalled();
                bool pcmRun = rr.PcManagerRunning != 0;
                double tempMb = Math.Round(rr.TempCleanedBytes / (1024.0 * 1024.0), 1);
                string src = triggeredBy == "omni" ? "Omni" : triggeredBy == "chat" ? "Omni Chat" : "G-Helper Rust";
                string rMsg = $"⚡ PC Boost selesai ({src}): RAM {rr.RamBeforePct}% → {rr.RamAfterPct}% (+{rr.RamFreedMb} MB bebas, {rr.TrimmedProcesses} proses) · Temp -{tempMb:0.0} MB ({rr.TempFilesDeleted} item).";
                return new PcBoostStateDto
                {
                    RamBeforePct = rr.RamBeforePct,
                    RamAfterPct = rr.RamAfterPct,
                    RamFreedMb = rr.RamFreedMb,
                    TempCleanedMb = tempMb,
                    TempFilesDeleted = rr.TempFilesDeleted,
                    TrimmedProcesses = rr.TrimmedProcesses,
                    PcManagerInstalled = pcmInst,
                    PcManagerRunning = pcmRun,
                    TriggeredBy = triggeredBy,
                    BoostedAt = DateTime.UtcNow.ToString("o"),
                    Message = rMsg,
                };
            }

            var (ramBeforePct, availBeforeMb) = GetMemoryUsage();

            int trimmed = 0;
            Process[]? allProcs = null;
            try
            {
                allProcs = Process.GetProcesses();
                var candidates = new List<(int Pid, long Mem)>();
                foreach (var p in allProcs)
                {
                    try
                    {
                        if (p.Id <= 4) continue;
                        if (BoostExcluded.Contains(p.ProcessName)) continue;
                        long ws = p.WorkingSet64;
                        if (ws >= 24L * 1024 * 1024)
                        {
                            candidates.Add((p.Id, ws));
                        }
                    }
                    catch { }
                }

                candidates.Sort((a, b) => b.Mem.CompareTo(a.Mem));
                int maxCount = Math.Min(28, candidates.Count);
                for (int i = 0; i < maxCount; i++)
                {
                    IntPtr h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_SET_QUOTA, false, candidates[i].Pid);
                    if (h != IntPtr.Zero)
                    {
                        try
                        {
                            if (EmptyWorkingSet(h)) trimmed++;
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine("RunPcBoost trim error: " + ex.Message);
            }
            finally
            {
                if (allProcs != null)
                    foreach (var p in allProcs) { try { p.Dispose(); } catch { } }
            }

            long tempFreedBytes = 0;
            int tempDeleted = 0;
            try
            {
                var tempDir = Path.GetTempPath();
                if (Directory.Exists(tempDir))
                {
                    foreach (var f in Directory.EnumerateFiles(tempDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        try
                        {
                            long sz = new FileInfo(f).Length;
                            File.Delete(f);
                            tempFreedBytes += sz;
                            tempDeleted++;
                        }
                        catch { }
                    }
                    foreach (var d in Directory.EnumerateDirectories(tempDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        try
                        {
                            long sz = 0;
                            try
                            {
                                int c = 0;
                                foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.TopDirectoryOnly))
                                {
                                    try { sz += new FileInfo(f).Length; } catch { }
                                    if (++c >= 80) break;
                                }
                            }
                            catch { }
                            Directory.Delete(d, true);
                            tempFreedBytes += sz;
                            tempDeleted++;
                        }
                        catch { }
                    }
                }
            }
            catch { }

            Thread.Sleep(250);
            var (ramAfterPct, availAfterMb) = GetMemoryUsage();
            long ramFreedMb = Math.Max(0, availAfterMb - availBeforeMb);
            double tempCleanedMb = Math.Round(tempFreedBytes / (1024.0 * 1024.0), 1);

            bool pcmInstalled = IsPcManagerInstalled();
            bool pcmRunning = IsPcManagerRunning();
            string srcLabel = triggeredBy == "omni" ? "Omni" : triggeredBy == "chat" ? "Omni Chat" : "G-Helper";
            string msg = $"⚡ PC Boost selesai ({srcLabel}): RAM {ramBeforePct}% → {ramAfterPct}% (+{ramFreedMb} MB bebas, {trimmed} proses) · Temp -{tempCleanedMb:0.0} MB ({tempDeleted} item).";

            return new PcBoostStateDto
            {
                RamBeforePct = ramBeforePct,
                RamAfterPct = ramAfterPct,
                RamFreedMb = ramFreedMb,
                TempCleanedMb = tempCleanedMb,
                TempFilesDeleted = tempDeleted,
                TrimmedProcesses = trimmed,
                PcManagerInstalled = pcmInstalled,
                PcManagerRunning = pcmRunning,
                TriggeredBy = triggeredBy,
                BoostedAt = DateTime.UtcNow.ToString("o"),
                Message = msg,
            };
        }

        /* ======================== Custom Apps & System Tools ======================== */

        private static bool IsProcessRunningAny(params string[] names)
        {
            foreach (var name in names)
            {
                Process[]? procs = null;
                try
                {
                    procs = Process.GetProcessesByName(name);
                    foreach (var p in procs)
                    {
                        try { if (!p.HasExited) return true; }
                        catch { return true; }
                    }
                }
                catch { }
                finally
                {
                    if (procs != null)
                        foreach (var p in procs) { try { p.Dispose(); } catch { } }
                }
            }
            return false;
        }

        private static bool FocusProcessWindowAny(params string[] names)
        {
            if (NativeRustCore.TryFocusProcessWindow(names)) return true;
            foreach (var name in names)
            {
                Process[]? procs = null;
                try
                {
                    procs = Process.GetProcessesByName(name);
                    foreach (var p in procs)
                    {
                        try
                        {
                            if (p.HasExited) continue;
                            if (p.MainWindowHandle != IntPtr.Zero)
                            {
                                ShowWindow(p.MainWindowHandle, SW_RESTORE);
                                SetForegroundWindow(p.MainWindowHandle);
                                return true;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                finally
                {
                    if (procs != null)
                        foreach (var p in procs) { try { p.Dispose(); } catch { } }
                }
            }
            return false;
        }

        public static string? FindYogurtExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates =
            {
                Path.Combine(local, "Programs", "Yogurt", "Yogurt.exe"),
                Path.Combine(profile, ".gemini", "antigravity", "scratch", "yogurt-custom", "app", "dist", "Yogurt-windows-x64.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsYogurtRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m) ? (m & NativeRustCore.FlagYogurt) != 0 : IsProcessRunningAny("Yogurt");

        public static bool LaunchYogurt()
        {
            if (FocusProcessWindowAny("Yogurt"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindYogurtExe();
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
                            Task.Delay(150).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
                        };
                    }
                    catch { try { proc.Dispose(); } catch { } }
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchYogurt: " + ex.Message); return false; }
        }

        public static string? FindBottomExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string primary = Path.Combine(local, "Apps", "bottom", "bin", "btm.exe");
            if (File.Exists(primary)) return primary;
            return FindOnPath("btm.exe");
        }

        public static bool LaunchBottom()
        {
            var exe = FindBottomExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                var wt = FindOnPath("wt.exe");
                if (!string.IsNullOrEmpty(wt))
                {
                    Process.Start(new ProcessStartInfo(wt, $"--title \"bottom (btm)\" \"{exe}\"")
                    {
                        UseShellExecute = true,
                    });
                }
                else
                {
                    Process.Start(new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                        UseShellExecute = true,
                    });
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchBottom: " + ex.Message); return false; }
        }

        public static string? FindRcloneExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string wingetRoot = Path.Combine(local, "Microsoft", "WinGet", "Packages", "Rclone.Rclone_Microsoft.Winget.Source_8wekyb3d8bbwe");
            try
            {
                if (Directory.Exists(wingetRoot))
                {
                    foreach (var f in Directory.EnumerateFiles(wingetRoot, "rclone.exe", SearchOption.AllDirectories))
                        return f;
                }
            }
            catch { }
            return FindOnPath("rclone.exe");
        }

        public static bool LaunchRcloneTerminal()
        {
            var exe = FindRcloneExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                string dir = Path.GetDirectoryName(exe) ?? "";
                string safeDir = dir.Replace("'", "''");
                string safeExe = exe.Replace("'", "''");
                string psScript = string.Join("\n", new[]
                {
                    $"$env:Path = '{safeDir};' + $env:Path",
                    "Write-Host '=== rclone Cloud Sync CLI ===' -ForegroundColor Cyan",
                    $"& '{safeExe}' version | Select-Object -First 2",
                    "Write-Host ''",
                    "Write-Host 'Remotes terkonfigurasi:' -ForegroundColor Yellow",
                    $"$r = & '{safeExe}' listremotes",
                    "if ($r) { $r } else { Write-Host '  (belum ada remote - ketik: rclone config)' -ForegroundColor DarkGray }",
                    "Write-Host ''",
                    "Write-Host 'Perintah cepat: rclone config | rclone sync | rclone rcd --rc-web-gui' -ForegroundColor Green",
                });
                string b64 = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(psScript));

                var wt = FindOnPath("wt.exe");
                if (!string.IsNullOrEmpty(wt))
                {
                    Process.Start(new ProcessStartInfo(wt, $"--title \"rclone CLI\" -- powershell.exe -NoLogo -NoExit -EncodedCommand {b64}")
                    {
                        UseShellExecute = true,
                    });
                }
                else
                {
                    Process.Start(new ProcessStartInfo("powershell.exe", $"-NoLogo -NoExit -EncodedCommand {b64}")
                    {
                        UseShellExecute = true,
                    });
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchRcloneTerminal: " + ex.Message); return false; }
        }

        public static string? FindCrystalDiskInfoExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                Path.Combine(local, "Programs", "CrystalDiskInfo", "DiskInfo64.exe"),
                @"C:\Program Files\CrystalDiskInfo\DiskInfo64.exe",
                @"C:\Program Files (x86)\CrystalDiskInfo\DiskInfo64.exe",
                Path.Combine(local, "Programs", "CrystalDiskInfo", "DiskInfo64A.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsCrystalDiskInfoRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m) ? (m & NativeRustCore.FlagCrystalDisk) != 0 : IsProcessRunningAny("DiskInfo64", "DiskInfo64A", "DiskInfo32");

        public static bool LaunchCrystalDiskInfo()
        {
            if (FocusProcessWindowAny("DiskInfo64", "DiskInfo64A", "DiskInfo32"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindCrystalDiskInfoExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                    UseShellExecute = true,
                });
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchCrystalDiskInfo: " + ex.Message); return false; }
        }

        public static string? FindSystemInformerExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                @"C:\Program Files\SystemInformer\SystemInformer.exe",
                @"C:\Program Files (x86)\SystemInformer\SystemInformer.exe",
                Path.Combine(local, "Programs", "SystemInformer", "SystemInformer.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsSystemInformerRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m) ? (m & NativeRustCore.FlagSysInformer) != 0 : IsProcessRunningAny("SystemInformer");

        public static bool LaunchSystemInformer()
        {
            if (FocusProcessWindowAny("SystemInformer"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindSystemInformerExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                    UseShellExecute = true,
                });
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchSystemInformer: " + ex.Message); return false; }
        }

        public static void OpenTaskManager()
        {
            try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); }
            catch (Exception ex) { Logger.WriteLine("OpenTaskManager: " + ex.Message); }
        }

        public static string? FindYaziExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string wingetRoot = Path.Combine(local, "Microsoft", "WinGet", "Packages", "sxyazi.yazi_Microsoft.Winget.Source_8wekyb3d8bbwe");
            try
            {
                if (Directory.Exists(wingetRoot))
                {
                    foreach (var f in Directory.EnumerateFiles(wingetRoot, "yazi.exe", SearchOption.AllDirectories))
                        return f;
                }
            }
            catch { }
            string prog = Path.Combine(local, "Programs", "Yazi", "yazi.exe");
            if (File.Exists(prog)) return prog;
            return FindOnPath("yazi.exe");
        }

        public static bool LaunchYazi(string? startDir = null)
        {
            var exe = FindYaziExe();
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                string targetDir = !string.IsNullOrWhiteSpace(startDir) && Directory.Exists(startDir)
                    ? startDir
                    : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var wt = FindOnPath("wt.exe");
                if (!string.IsNullOrEmpty(wt))
                {
                    Process.Start(new ProcessStartInfo(wt, $"--title \"Yazi File Manager\" -d \"{targetDir}\" \"{exe}\"")
                    {
                        UseShellExecute = true,
                    });
                }
                else
                {
                    Process.Start(new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = targetDir,
                        UseShellExecute = true,
                    });
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchYazi: " + ex.Message); return false; }
        }

        public static string? FindConcatExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                Path.Combine(local, "Programs", "Concat", "concat.exe"),
                @"C:\Program Files\Concat\concat.exe",
                Path.Combine(local, "Concat", "concat.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsConcatRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m) ? (m & NativeRustCore.FlagConcat) != 0 : IsProcessRunningAny("concat", "Concat");

        public static bool LaunchConcat()
        {
            if (FocusProcessWindowAny("concat", "Concat"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindConcatExe();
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
                            Task.Delay(150).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
                        };
                    }
                    catch { try { proc.Dispose(); } catch { } }
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchConcat: " + ex.Message); return false; }
        }

        public static string? FindLiveWallpaperUiExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates =
            {
                Path.Combine(local, "Programs", "LiveWallpaper", "wallpaper_ui.exe"),
                Path.Combine(profile, ".gemini", "antigravity", "scratch", "live-wallpaper", "target", "release", "wallpaper_ui.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static string? FindLiveWallpaperDaemonExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates =
            {
                Path.Combine(local, "Programs", "LiveWallpaper", "wallpaper_daemon.exe"),
                Path.Combine(profile, ".gemini", "antigravity", "scratch", "live-wallpaper", "target", "release", "wallpaper_daemon.exe"),
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        public static bool IsLiveWallpaperRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m)
                ? (m & NativeRustCore.FlagLiveWallpaper) != 0
                : IsProcessRunningAny("wallpaper_daemon", "wallpaper_ui");

        public static bool LaunchLiveWallpaper()
        {
            if (FocusProcessWindowAny("wallpaper_ui"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindLiveWallpaperUiExe() ?? FindLiveWallpaperDaemonExe();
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
                            Task.Delay(150).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
                        };
                    }
                    catch { try { proc.Dispose(); } catch { } }
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchLiveWallpaper: " + ex.Message); return false; }
        }

        public static string? FindFigCraftExe()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string baseDir = Path.Combine(local, "Programs", "FigCraft");
            string direct = Path.Combine(baseDir, "figcraft.exe");
            if (File.Exists(direct)) return direct;
            try
            {
                if (Directory.Exists(baseDir))
                {
                    foreach (var f in Directory.EnumerateFiles(baseDir, "figcraft.exe", SearchOption.AllDirectories))
                        return f;
                }
            }
            catch { }
            const string pf = @"C:\Program Files\FigCraft\figcraft.exe";
            return File.Exists(pf) ? pf : null;
        }

        public static bool IsFigCraftRunning()
            => NativeRustCore.TryScanTrackedApps(out uint m) ? (m & NativeRustCore.FlagFigCraft) != 0 : IsProcessRunningAny("figcraft", "FigCraft");

        public static bool LaunchFigCraft()
        {
            if (FocusProcessWindowAny("figcraft", "FigCraft"))
            {
                OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true);
                return true;
            }
            var exe = FindFigCraftExe();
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
                            Task.Delay(150).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
                        };
                    }
                    catch { try { proc.Dispose(); } catch { } }
                }
                return true;
            }
            catch (Exception ex) { Logger.WriteLine("LaunchFigCraft: " + ex.Message); return false; }
        }

        private static string? FindOnPath(string fileName)
        {
            try
            {
                var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    var full = Path.Combine(dir.Trim(), fileName);
                    if (File.Exists(full)) return full;
                }
            }
            catch { }
            return null;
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
