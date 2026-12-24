using GHelper.Battery;
using GHelper.Display;
using GHelper.Helpers;
using GHelper.Mode;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GHelper.Omni
{
    /// <summary>
    /// Zero-ACL Real-Time 2-Way Local HTTP/JSON Bridge:
    /// - G-Helper Omni listens on 127.0.0.1:38422 (`GET /health`, `GET /state`, `POST /sync`, `POST /action`)
    /// - Omni Assistant Rust listens on 127.0.0.1:38421 (`GET /health`, `GET /state`, `POST /sync`, `POST /action`)
    /// </summary>
    public static class OmniSyncBridge
    {
        public const int GHelperPort = 38422;
        public const string OmniBaseUrl = "http://127.0.0.1:38421";
        public const string PhoneBoxBaseUrl = "http://127.0.0.1:8765";
        private const string TokenHeaderName = "X-Omni-Token";
        private static readonly object TokenLock = new();
        private static string? _cachedToken;

        private static string GetOrCreateSharedToken()
        {
            lock (TokenLock)
            {
                try
                {
                    string dir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "omni-assistant");
                    string tokenFile = Path.Combine(dir, "ipc-bridge.token");
                    if (File.Exists(tokenFile))
                    {
                        string existing = File.ReadAllText(tokenFile, Encoding.UTF8).Trim();
                        if (existing.Length >= 32)
                        {
                            _cachedToken = existing;
                            return existing;
                        }
                    }
                    if (!string.IsNullOrEmpty(_cachedToken)) return _cachedToken;
                    Directory.CreateDirectory(dir);
                    string fresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                    File.WriteAllText(tokenFile, fresh, Encoding.UTF8);
                    _cachedToken = fresh;
                    return fresh;
                }
                catch
                {
                    _cachedToken ??= Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                    return _cachedToken;
                }
            }
        }

        private static bool VerifyToken(string? provided)
        {
            if (string.IsNullOrWhiteSpace(provided)) return false;
            string expected = GetOrCreateSharedToken();
            byte[] a = Encoding.UTF8.GetBytes(provided.Trim());
            byte[] b = Encoding.UTF8.GetBytes(expected);
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMilliseconds(500) };
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false,
        };

        private static TcpListener? _listener;
        private static CancellationTokenSource? _cts;
        private static System.Timers.Timer? _heartbeatTimer;
        private static System.Timers.Timer? _processWatchTimer;
        private static long _revision = 1;
        private static volatile bool _suppressOutbound = false;
        private static uint _lastTrackedMask = 0;
        public static uint CurrentTrackedMask => _lastTrackedMask;

        public static string ControlMode { get; private set; } = AppConfig.GetString("omni_control_mode", "auto") == "manual" ? "manual" : "auto";
        public static bool OmniConnected { get; private set; } = false;
        public static PcBoostStateDto? LastBoost { get; private set; }
        public static volatile bool BoostInProgress = false;
        public static event Action? StateUpdated;

        public static void Start()
        {
            if (_listener != null) return;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            // Restore persisted Target Mode if user left it on
            if (AppConfig.Is("omni_target_mode"))
            {
                TargetModeOverlay.SetEnabled(true);
            }

            Task.Run(() => RunServerLoop(ct), ct);

            // Initial sync pull from Omni Assistant (if already running)
            Task.Run(async () =>
            {
                await Task.Delay(500);
                await PullFromOmniAsync();
            });

            _heartbeatTimer = new System.Timers.Timer(12000);
            _heartbeatTimer.Elapsed += async (_, _) => await PingOmniAsync();
            _heartbeatTimer.Start();

            _lastTrackedMask = ScanAllTrackedAppsMask();
            _processWatchTimer = new System.Timers.Timer(2000);
            _processWatchTimer.Elapsed += (_, _) =>
            {
                bool uiVisible = (Program.settingsForm?.Visible ?? false)
                    || (Program.settingsForm?.myAsusSuiteForm?.Visible ?? false);
                double wantInterval = uiVisible ? 1500 : 4000;
                if (_processWatchTimer != null && Math.Abs(_processWatchTimer.Interval - wantInterval) > 100)
                {
                    _processWatchTimer.Interval = wantInterval;
                }
                RefreshLiveAppStatusesNow(forceUi: false);
            };
            _processWatchTimer.Start();

            // Trim startup working set cleanly once initial UI settles in background
            Task.Delay(4000).ContinueWith(_ =>
            {
                bool uiVisible = (Program.settingsForm?.Visible ?? false)
                    || (Program.settingsForm?.myAsusSuiteForm?.Visible ?? false);
                if (!uiVisible) NativeRustCore.TrimIdleMemory();
            });
        }

        private static uint ScanAllTrackedAppsMask()
        {
            if (NativeRustCore.TryScanTrackedApps(out uint mask)) return mask;
            uint m = 0;
            if (MyAsusNativeControl.IsAiStudioCameraRunning()) m |= NativeRustCore.FlagAiCamera;
            if (MyAsusNativeControl.IsYogurtRunning()) m |= NativeRustCore.FlagYogurt;
            if (MyAsusNativeControl.IsSystemInformerRunning()) m |= NativeRustCore.FlagSysInformer;
            if (MyAsusNativeControl.IsCrystalDiskInfoRunning()) m |= NativeRustCore.FlagCrystalDisk;
            if (MyAsusNativeControl.IsConcatRunning()) m |= NativeRustCore.FlagConcat;
            if (MyAsusNativeControl.IsFigCraftRunning()) m |= NativeRustCore.FlagFigCraft;
            if (MyAsusNativeControl.IsPcManagerRunning()) m |= NativeRustCore.FlagPcManager;
            if (MyAsusNativeControl.IsLiveWallpaperRunning()) m |= NativeRustCore.FlagLiveWallpaper;
            return m;
        }

        public static void Stop()
        {
            try { _processWatchTimer?.Stop(); _processWatchTimer?.Dispose(); } catch { }
            _processWatchTimer = null;
            try { _heartbeatTimer?.Stop(); _heartbeatTimer?.Dispose(); } catch { }
            _heartbeatTimer = null;
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
            _listener = null;
            TargetModeOverlay.DisposeAll();
        }

        public static void RefreshAiCameraStatusNow(bool forcePushToOmni = false)
        {
            RefreshLiveAppStatusesNow(forceUi: forcePushToOmni, forcePushToOmni: forcePushToOmni);
        }

        public static void RefreshLiveAppStatusesNow(bool forceUi = false, bool forcePushToOmni = false)
        {
            uint nextMask = ScanAllTrackedAppsMask();
            uint prevMask = _lastTrackedMask;
            _lastTrackedMask = nextMask;

            bool camChanged = (nextMask & NativeRustCore.FlagAiCamera) != (prevMask & NativeRustCore.FlagAiCamera);
            bool anyChanged = nextMask != prevMask;

            if (anyChanged || forceUi)
            {
                RaiseStateUpdated();
            }
            if ((camChanged || forcePushToOmni) && !_suppressOutbound)
            {
                PushPatchAsync(new UnifiedSyncPatchDto());
            }
        }

        private static async Task RunServerLoop(CancellationToken ct)
        {
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, GHelperPort);
                _listener.Start();
                Logger.WriteLine($"OmniSyncBridge listening on 127.0.0.1:{GHelperPort}");

                while (!ct.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync(ct);
                    _ = Task.Run(() => HandleClientAsync(client), ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.WriteLine("OmniSyncBridge server stopped: " + ex.Message);
            }
        }

        private static async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 2000;
                    client.SendTimeout = 2000;
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);

                    string? requestLine = await reader.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(requestLine)) return;
                    var parts = requestLine.Split(' ');
                    if (parts.Length < 2) return;
                    string method = parts[0];
                    string path = parts[1];

                    int contentLength = 0;
                    string? hostHeader = null;
                    string? originHeader = null;
                    string? secFetchSite = null;
                    string? tokenHeader = null;
                    string? line;
                    while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync()))
                    {
                        int colon = line.IndexOf(':');
                        if (colon > 0)
                        {
                            string key = line[..colon].Trim();
                            string val = line[(colon + 1)..].Trim();
                            if (key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                                int.TryParse(val, out contentLength);
                            else if (key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                                hostHeader = val;
                            else if (key.Equals("Origin", StringComparison.OrdinalIgnoreCase))
                                originHeader = val;
                            else if (key.Equals("Sec-Fetch-Site", StringComparison.OrdinalIgnoreCase))
                                secFetchSite = val;
                            else if (key.Equals(TokenHeaderName, StringComparison.OrdinalIgnoreCase))
                                tokenHeader = val;
                        }
                    }

                    string body = "";
                    if (contentLength > 0 && contentLength < 262144)
                    {
                        char[] buf = new char[contentLength];
                        int readTotal = 0;
                        while (readTotal < contentLength)
                        {
                            int n = await reader.ReadAsync(buf, readTotal, contentLength - readTotal);
                            if (n <= 0) break;
                            readTotal += n;
                        }
                        body = new string(buf, 0, readTotal);
                    }

                    string status = "200 OK";
                    string respJson;

                    bool badHost = !string.IsNullOrEmpty(hostHeader)
                        && !hostHeader.Equals($"127.0.0.1:{GHelperPort}", StringComparison.OrdinalIgnoreCase)
                        && !hostHeader.Equals($"localhost:{GHelperPort}", StringComparison.OrdinalIgnoreCase)
                        && !hostHeader.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                        && !hostHeader.Equals("localhost", StringComparison.OrdinalIgnoreCase);
                    bool badOrigin = !string.IsNullOrEmpty(originHeader)
                        && !originHeader.Equals($"http://127.0.0.1:{GHelperPort}", StringComparison.OrdinalIgnoreCase)
                        && !originHeader.Equals($"http://localhost:{GHelperPort}", StringComparison.OrdinalIgnoreCase)
                        && !originHeader.Equals("http://127.0.0.1:38421", StringComparison.OrdinalIgnoreCase)
                        && !originHeader.Equals("http://localhost:38421", StringComparison.OrdinalIgnoreCase)
                        && !originHeader.Equals("http://tauri.localhost", StringComparison.OrdinalIgnoreCase)
                        && !originHeader.Equals("https://tauri.localhost", StringComparison.OrdinalIgnoreCase);
                    bool crossSite = string.Equals(secFetchSite, "cross-site", StringComparison.OrdinalIgnoreCase);

                    if (badHost || badOrigin || crossSite)
                    {
                        status = "403 Forbidden";
                        respJson = "{\"ok\":false,\"error\":\"forbidden_origin_or_host\"}";
                    }
                    else if (method == "POST" && !VerifyToken(tokenHeader))
                    {
                        status = "401 Unauthorized";
                        respJson = "{\"ok\":false,\"error\":\"missing_or_invalid_token\"}";
                    }
                    else if (method == "GET" && path == "/health")
                    {
                        OmniConnected = true;
                        respJson = "{\"ok\":true,\"app\":\"g-helper-omni\",\"authRequired\":true}";
                    }
                    else if (method == "GET" && path == "/state")
                    {
                        OmniConnected = true;
                        respJson = JsonSerializer.Serialize(BuildCurrentState(), JsonOpts);
                    }
                    else if (method == "POST" && path == "/sync")
                    {
                        OmniConnected = true;
                        var incoming = JsonSerializer.Deserialize<UnifiedSyncStateDto>(body, JsonOpts);
                        if (incoming != null)
                        {
                            ApplyIncomingStateFromOmni(incoming);
                            respJson = JsonSerializer.Serialize(BuildCurrentState(), JsonOpts);
                        }
                        else
                        {
                            status = "400 Bad Request";
                            respJson = "{\"error\":\"invalid_json\"}";
                        }
                    }
                    else if (method == "POST" && path == "/action")
                    {
                        OmniConnected = true;
                        if (body.Contains("show_window", StringComparison.OrdinalIgnoreCase))
                        {
                            Program.settingsForm?.BeginInvoke(() => Program.SettingsToggle(false));
                        }
                        else if (body.Contains("open_myasus_panel", StringComparison.OrdinalIgnoreCase))
                        {
                            Program.settingsForm?.BeginInvoke(() => Program.settingsForm.OpenMyAsusSuiteForm());
                        }
                        else if (body.Contains("open_pc_manager", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.OpenPcManager();
                        }
                        else if (body.Contains("run_pc_boost", StringComparison.OrdinalIgnoreCase))
                        {
                            _ = RunBoostAndSyncAsync("omni");
                        }
                        else if (body.Contains("open_yogurt", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchYogurt();
                        }
                        else if (body.Contains("open_bottom", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchBottom();
                        }
                        else if (body.Contains("open_rclone", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchRcloneTerminal();
                        }
                        else if (body.Contains("open_crystaldiskinfo", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchCrystalDiskInfo();
                        }
                        else if (body.Contains("open_system_informer", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchSystemInformer();
                        }
                        else if (body.Contains("open_concat", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchConcat();
                        }
                        else if (body.Contains("open_figcraft", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchFigCraft();
                        }
                        else if (body.Contains("open_yazi", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchYazi();
                        }
                        else if (body.Contains("open_live_wallpaper", StringComparison.OrdinalIgnoreCase))
                        {
                            MyAsusNativeControl.LaunchLiveWallpaper();
                        }
                        respJson = "{\"ok\":true}";
                    }
                    else
                    {
                        status = "404 Not Found";
                        respJson = "{\"error\":\"not_found\"}";
                    }

                    byte[] payload = Encoding.UTF8.GetBytes(respJson);
                    string header = $"HTTP/1.1 {status}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
                    byte[] hdrBytes = Encoding.ASCII.GetBytes(header);
                    await stream.WriteAsync(hdrBytes);
                    await stream.WriteAsync(payload);
                    await stream.FlushAsync();
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("OmniSyncBridge client error: " + ex.Message);
                }
            }
        }

        public static UnifiedSyncStateDto BuildCurrentState()
        {
            int perf = Modes.GetCurrentBase();
            string fanMode = perf switch
            {
                AsusACPI.PerformanceTurbo or AsusACPI.PerformanceFullSpeed => "performance",
                AsusACPI.PerformanceSilent => "whisper",
                _ => "standard",
            };

            int limit = BatteryControl.chargeFull ? 100 : AppConfig.Get("charge_limit", 80);
            if (limit < 40 || limit > 100) limit = 80;
            string batMode = limit <= 65 ? "lifespan" : limit <= 85 ? "balanced" : "full";

            int hz = AppConfig.Get("frequency", 120);
            if (hz < 30) hz = 120;

            return new UnifiedSyncStateDto
            {
                Revision = Interlocked.Increment(ref _revision),
                Source = "ghelper",
                ControlMode = ControlMode,
                FanMode = fanMode,
                BatteryMode = batMode,
                BatteryLimit = limit,
                RefreshRateHz = hz,
                AutoRefreshRate = AppConfig.Is("screen_auto"),
                AwakeEnabled = false,
                AiCameraRunning = MyAsusNativeControl.IsAiStudioCameraRunning(),
                MyAsus = MyAsusNativeControl.BuildSnapshot(),
                LastBoost = LastBoost,
                UpdatedAt = DateTime.UtcNow.ToString("o"),
            };
        }

        public static Task<PcBoostStateDto?> RunBoostAndSyncAsync(string triggeredBy = "ghelper")
        {
            if (BoostInProgress) return Task.FromResult(LastBoost);
            BoostInProgress = true;
            RaiseStateUpdated();

            return Task.Run(() =>
            {
                try
                {
                    var result = MyAsusNativeControl.RunPcBoost(triggeredBy);
                    LastBoost = result;
                    if (!_suppressOutbound)
                    {
                        PushPatchAsync(new UnifiedSyncPatchDto { LastBoost = result });
                    }
                    return result;
                }
                finally
                {
                    BoostInProgress = false;
                    RaiseStateUpdated();
                }
            });
        }

        public static void SetControlMode(string mode, bool pushToOmni = true)
        {
            string norm = string.Equals(mode, "manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "auto";
            ControlMode = norm;
            AppConfig.Set("omni_control_mode", norm);

            if (pushToOmni && !_suppressOutbound)
            {
                PushPatchAsync(new UnifiedSyncPatchDto { ControlMode = norm });
            }
            RaiseStateUpdated();
        }

        public static void NotifyLocalFanChanged(int ghelperPerfMode)
        {
            if (_suppressOutbound) return;
            string fan = ghelperPerfMode switch
            {
                AsusACPI.PerformanceTurbo or AsusACPI.PerformanceFullSpeed => "performance",
                AsusACPI.PerformanceSilent => "whisper",
                _ => "standard",
            };
            PushPatchAsync(new UnifiedSyncPatchDto { FanMode = fan });
            RaiseStateUpdated();
        }

        public static void NotifyLocalBatteryChanged(int limit)
        {
            if (_suppressOutbound) return;
            string bm = limit <= 65 ? "lifespan" : limit <= 85 ? "balanced" : "full";
            PushPatchAsync(new UnifiedSyncPatchDto { BatteryLimit = limit, BatteryMode = bm });
            RaiseStateUpdated();
        }

        public static void NotifyLocalScreenChanged(bool autoRefresh, int hz)
        {
            if (_suppressOutbound) return;
            PushPatchAsync(new UnifiedSyncPatchDto { AutoRefreshRate = autoRefresh, RefreshRateHz = hz });
            RaiseStateUpdated();
        }

        public static void NotifyLocalMyAsusChanged(MyAsusPatchDto patch)
        {
            if (_suppressOutbound) return;
            PushPatchAsync(new UnifiedSyncPatchDto { MyAsus = patch });
            RaiseStateUpdated();
        }

        public static void SendActionToOmni(string action)
        {
            Task.Run(async () =>
            {
                try
                {
                    var json = JsonSerializer.Serialize(new { action });
                    using var req = new HttpRequestMessage(HttpMethod.Post, $"{OmniBaseUrl}/action")
                    {
                        Content = new StringContent(json, Encoding.UTF8, "application/json")
                    };
                    req.Headers.TryAddWithoutValidation(TokenHeaderName, GetOrCreateSharedToken());
                    var res = await Http.SendAsync(req);
                    OmniConnected = res.IsSuccessStatusCode;
                }
                catch
                {
                    OmniConnected = false;
                }
                RaiseStateUpdated();
            });
        }

        public static void PushPatchAsync(UnifiedSyncPatchDto patch)
        {
            patch.Source = "ghelper";
            patch.Revision = Interlocked.Increment(ref _revision);
            Task.Run(async () =>
            {
                string tok = GetOrCreateSharedToken();
                try
                {
                    var json = JsonSerializer.Serialize(patch, JsonOpts);
                    using var req = new HttpRequestMessage(HttpMethod.Post, $"{OmniBaseUrl}/sync")
                    {
                        Content = new StringContent(json, Encoding.UTF8, "application/json")
                    };
                    req.Headers.TryAddWithoutValidation(TokenHeaderName, tok);
                    var res = await Http.SendAsync(req);
                    OmniConnected = res.IsSuccessStatusCode;
                }
                catch
                {
                    OmniConnected = false;
                }
                try
                {
                    var fullJson = JsonSerializer.Serialize(BuildCurrentState(), JsonOpts);
                    using var pbReq = new HttpRequestMessage(HttpMethod.Post, $"{PhoneBoxBaseUrl}/api/ghelper/inbound")
                    {
                        Content = new StringContent(fullJson, Encoding.UTF8, "application/json")
                    };
                    pbReq.Headers.TryAddWithoutValidation(TokenHeaderName, tok);
                    await Http.SendAsync(pbReq);
                }
                catch { }
                RaiseStateUpdated();
            });
        }

        public static async Task PingOmniAsync()
        {
            bool prev = OmniConnected;
            try
            {
                var res = await Http.GetAsync($"{OmniBaseUrl}/health");
                OmniConnected = res.IsSuccessStatusCode;
            }
            catch
            {
                OmniConnected = false;
            }
            if (prev != OmniConnected) RaiseStateUpdated();
        }

        public static async Task PullFromOmniAsync()
        {
            try
            {
                var res = await Http.GetAsync($"{OmniBaseUrl}/state");
                if (res.IsSuccessStatusCode)
                {
                    OmniConnected = true;
                    string json = await res.Content.ReadAsStringAsync();
                    var state = JsonSerializer.Deserialize<UnifiedSyncStateDto>(json, JsonOpts);
                    if (state != null) ApplyIncomingStateFromOmni(state);
                }
            }
            catch
            {
                OmniConnected = false;
            }
            RaiseStateUpdated();
        }

        private static void ApplyIncomingStateFromOmni(UnifiedSyncStateDto state)
        {
            if (Program.settingsForm == null || !Program.settingsForm.IsHandleCreated) return;

            Program.settingsForm.BeginInvoke(() =>
            {
                _suppressOutbound = true;
                try
                {
                    // 1. Control Mode (Auto / Manual)
                    if (!string.IsNullOrWhiteSpace(state.ControlMode))
                    {
                        ControlMode = state.ControlMode.Equals("manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "auto";
                        AppConfig.Set("omni_control_mode", ControlMode);
                    }

                    // 2. Fan Profile (Whisper/Silent = 2, Balanced/Standard = 0, Turbo/Performance = 1)
                    int targetPerf = (state.FanMode ?? "standard").ToLowerInvariant() switch
                    {
                        "performance" or "turbo" => AsusACPI.PerformanceTurbo,
                        "whisper" or "silent" => AsusACPI.PerformanceSilent,
                        _ => AsusACPI.PerformanceBalanced,
                    };
                    if (Modes.GetCurrentBase() != targetPerf)
                    {
                        Modes.SetCurrent(targetPerf);
                        Program.settingsForm.ShowMode(targetPerf);
                    }

                    // 3. Battery Charge Limit
                    int targetLim = state.BatteryLimit > 0
                        ? state.BatteryLimit
                        : (state.BatteryMode?.ToLowerInvariant() switch
                        {
                            "lifespan" => 60,
                            "full" => 100,
                            _ => 80,
                        });
                    if (targetLim >= 40 && targetLim <= 100)
                    {
                        int curLim = BatteryControl.chargeFull ? 100 : AppConfig.Get("charge_limit", 80);
                        if (curLim != targetLim)
                        {
                            AppConfig.Set("charge_limit", targetLim);
                            BatteryControl.chargeFull = targetLim >= 100;
                            Program.settingsForm.VisualiseBattery(targetLim);
                        }
                    }

                    // 4. Refresh Rate
                    AppConfig.Set("screen_auto", state.AutoRefreshRate ? 1 : 0);
                    if (state.RefreshRateHz >= 30) AppConfig.Set("frequency", state.RefreshRateHz);
                    ScreenControl.InitScreen();

                    // 5. MyASUS / OLED / Input / Camera / Target Mode
                    if (state.MyAsus != null)
                    {
                        var m = state.MyAsus;
                        if (AppConfig.Is("fn_lock") != m.FnLock)
                        {
                            AppConfig.Set("fn_lock", m.FnLock ? 1 : 0);
                            Program.settingsForm.VisualiseFnLock();
                        }

                        MyAsusNativeControl.SetKeyboardBacklightSleep(m.KbdBacklightSleepMode, m.KbdBacklightTimeoutMinutes);

                        if (TargetModeOverlay.IsEnabled != m.TargetModeEnabled)
                        {
                            TargetModeOverlay.SetEnabled(m.TargetModeEnabled);
                        }

                        AppConfig.Set("omni_tru2life", m.Tru2LifeEnabled ? 1 : 0);

                        if (m.OledFlickerFreeDimming >= 0 && m.OledFlickerFreeDimming <= 100
                            && Math.Abs(VisualControl.GetBrightness() - m.OledFlickerFreeDimming) >= 2)
                        {
                            AppConfig.Set("brightness", m.OledFlickerFreeDimming);
                            Program.settingsForm.VisualiseBrightness();
                        }

                        if (!string.IsNullOrWhiteSpace(m.VisualMode) || !string.IsNullOrWhiteSpace(m.ColorGamut))
                        {
                            int visEnum = (int)MyAsusNativeControl.StringToVisualEnum(m.VisualMode);
                            int gamutEnum = MyAsusNativeControl.StringToGamutEnum(m.ColorGamut);
                            Program.settingsForm.SyncVisualAndGamutFromOmni(visEnum, gamutEnum);
                        }
                    }

                    // 6. Live PC Boost State Sync from Omni / Chat
                    if (state.LastBoost != null && !string.IsNullOrWhiteSpace(state.LastBoost.BoostedAt))
                    {
                        if (LastBoost == null || string.CompareOrdinal(state.LastBoost.BoostedAt, LastBoost.BoostedAt) >= 0)
                        {
                            LastBoost = state.LastBoost;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("ApplyIncomingStateFromOmni error: " + ex.Message);
                }
                finally
                {
                    _suppressOutbound = false;
                }

                RaiseStateUpdated();
            });
        }

        private static void RaiseStateUpdated()
        {
            try
            {
                if (Program.settingsForm != null && Program.settingsForm.IsHandleCreated)
                {
                    Program.settingsForm.BeginInvoke(() =>
                    {
                        Program.settingsForm.VisualiseOmniBar();
                        StateUpdated?.Invoke();
                    });
                }
            }
            catch { }
        }
    }
}
