using GHelper.Display;
using GHelper.Mode;
using GHelper.UI;
using NAudio.CoreAudioApi;

namespace GHelper.Omni
{
    /// <summary>
    /// Complete MyASUS + OLED Care + Input + Audio + AI Studio Camera Suite inside G-Helper Omni Edition.
    /// Every setting syncs live 2-way with Omni Assistant (chat + panel).
    /// </summary>
    public sealed class MyAsusSuiteForm : RForm
    {
        private bool _updatingUi = false;

        // Top Control Mode + Sync bar
        private readonly Label _lblSyncStatus = new();
        private readonly RButton _btnModeAuto = new();
        private readonly RButton _btnModeManual = new();
        private readonly RButton _btnOpenOmniChat = new();

        // Fan Profile
        private readonly RButton _btnFanWhisper = new();
        private readonly RButton _btnFanStandard = new();
        private readonly RButton _btnFanPerformance = new();

        // OLED Care & Display Visual
        private readonly RCheckBox _chkPixelRefresh = new();
        private readonly RCheckBox _chkTaskbarHide = new();
        private readonly RCheckBox _chkTaskbarTrans = new();
        private readonly RCheckBox _chkTru2Life = new();
        private readonly RCheckBox _chkTargetMode = new();

        // Input Device Settings & Keyboard Backlight Sleep
        private readonly RCheckBox _chkTouchpad = new();
        private readonly RCheckBox _chkFnLock = new();
        private readonly RComboBox _comboKbdSleepMode = new();
        private readonly RComboBox _comboKbdTimeout = new();

        // AI Studio Camera & Audio
        private readonly RComboBox _comboCameraMode = new();
        private readonly RButton _btnOpenAiCamera = new();
        private readonly RComboBox _comboMicDevice = new();
        private readonly RComboBox _comboSpkDevice = new();
        private readonly RCheckBox _chkMicMute = new();
        private readonly RCheckBox _chkSpkMute = new();
        private readonly Label _lblMyAsusAudio = new();
        private readonly RButton _btnOpenMyAsus = new();

        public MyAsusSuiteForm()
        {
            Text = "MyASUS Suite & Omni Sync — VivoBook S5402ZA";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(575, 680);
            AutoScroll = false;
            Padding = new Padding(12);

            BuildLayout();
            InitTheme(false);
            WireEvents();
            RefreshFromCurrentState();

            OmniSyncBridge.StateUpdated += OnBridgeUpdated;
            FormClosed += (_, _) => OmniSyncBridge.StateUpdated -= OnBridgeUpdated;
        }

        private void OnBridgeUpdated()
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(RefreshFromCurrentState);
        }

        private Panel CreateSectionCard(string title, string subtitle, out FlowLayoutPanel body)
        {
            var card = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 512,
                Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 0, 0, 10),
                BackColor = Color.FromArgb(36, 36, 36),
            };

            var stack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 486,
                Margin = new Padding(0),
            };

            var lblTitle = new Label
            {
                Text = title,
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                Margin = new Padding(0, 0, 0, 2),
            };
            stack.Controls.Add(lblTitle);

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                var lblSub = new Label
                {
                    Text = subtitle,
                    AutoSize = true,
                    MaximumSize = new Size(480, 0),
                    Font = new Font("Segoe UI", 8.3F),
                    ForeColor = Color.FromArgb(175, 175, 175),
                    Margin = new Padding(0, 0, 0, 6),
                };
                stack.Controls.Add(lblSub);
            }

            body = stack;
            card.Controls.Add(stack);
            return card;
        }

        private static RButton StyleButton(RButton btn, string text, int width, int height, Color borderColor)
        {
            btn.Text = text;
            btn.Size = new Size(width, height);
            btn.BorderColor = borderColor;
            btn.Font = new Font("Segoe UI Semibold", 8.8F);
            btn.Margin = new Padding(0, 2, 8, 2);
            return btn;
        }

        private static RCheckBox StyleCheck(RCheckBox chk, string text)
        {
            chk.Text = text;
            chk.AutoSize = true;
            chk.Font = new Font("Segoe UI", 9F);
            chk.ForeColor = Color.FromArgb(235, 235, 235);
            chk.Margin = new Padding(0, 3, 0, 3);
            return chk;
        }

        private void BuildLayout()
        {
            var scrollHost = new SmoothScrollPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(2, 2, 6, 8),
            };

            var root = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(2),
            };

            // 1. Omni Control Mode & Live Sync
            var cardMode = CreateSectionCard(
                "Mode Kontrol Global (Omni Assistant ↔ G-Helper)",
                "Ubah dari sini atau langsung lewat chat Omni — keduanya otomatis sinkron real-time.",
                out var modeBody);

            _lblSyncStatus.AutoSize = true;
            _lblSyncStatus.Font = new Font("Segoe UI Semibold", 8.5F);
            _lblSyncStatus.Margin = new Padding(0, 0, 0, 6);
            modeBody.Controls.Add(_lblSyncStatus);

            var rowMode = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            rowMode.Controls.Add(StyleButton(_btnModeAuto, "Otomatis (Omni)", 152, 34, colorEco));
            rowMode.Controls.Add(StyleButton(_btnModeManual, "Manual", 145, 34, colorCustom));
            rowMode.Controls.Add(StyleButton(_btnOpenOmniChat, "Buka Omni Chat", 155, 34, colorStandard));
            modeBody.Controls.Add(rowMode);
            root.Controls.Add(cardMode);

            // 2. Fan Profile (MyASUS 3-mode)
            var cardFan = CreateSectionCard(
                "Fan Profile (MyASUS / ATKACPI)",
                "Performance (Turbo), Standard (Balanced), atau Whisper (Silent).",
                out var fanBody);

            var rowFan = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            rowFan.Controls.Add(StyleButton(_btnFanWhisper, "Whisper / Silent", 152, 34, colorEco));
            rowFan.Controls.Add(StyleButton(_btnFanStandard, "Standard / Balanced", 152, 34, colorStandard));
            rowFan.Controls.Add(StyleButton(_btnFanPerformance, "Performance / Turbo", 152, 34, colorTurbo));
            fanBody.Controls.Add(rowFan);
            root.Controls.Add(cardFan);

            // 3. ASUS OLED Care, Tru2Life & Target Mode
            var cardOled = CreateSectionCard(
                "ASUS OLED Care, Tru2Life & Target Mode",
                "Pixel Shift permanen aktif dari firmware. Semua kontrol di bawah berjalan 100% native.",
                out var oledBody);

            oledBody.Controls.Add(StyleCheck(_chkPixelRefresh, "OLED Pixel Refresh — Screen saver OLED setelah idle 30 menit"));
            oledBody.Controls.Add(StyleCheck(_chkTaskbarHide, "Automatically hide Windows taskbar in desktop mode"));
            oledBody.Controls.Add(StyleCheck(_chkTaskbarTrans, "Windows taskbar transparency effect"));
            oledBody.Controls.Add(StyleCheck(_chkTru2Life, "Tru2Life — Optimasi ketajaman & kontras video (Intel IGCL native)"));
            oledBody.Controls.Add(StyleCheck(_chkTargetMode, "Target Mode — Redupkan area non-aktif, fokus ke jendela aktif"));
            root.Controls.Add(cardOled);

            // 4. Input Device Settings & Keyboard Backlight Sleep
            var cardInput = CreateSectionCard(
                "Input Device & Keyboard Backlight Sleep Mode",
                "Kunci/buka Touchpad, Function Key (Fn-Lock), dan timer tidur lampu keyboard.",
                out var inputBody);

            inputBody.Controls.Add(StyleCheck(_chkTouchpad, "Touchpad Unlock (centang = aktif, hapus centang = kunci touchpad)"));
            inputBody.Controls.Add(StyleCheck(_chkFnLock, "Locked Fn Key (F1–F12 jalankan hotkey; off = Normal F1–F12)"));

            var rowKbd = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            _comboKbdSleepMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboKbdSleepMode.Width = 285;
            _comboKbdSleepMode.Items.AddRange(new object[]
            {
                "Do nothing (Always On)",
                "While on battery or on AC power",
                "While on battery power only",
            });
            _comboKbdSleepMode.Margin = new Padding(0, 0, 8, 0);

            _comboKbdTimeout.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboKbdTimeout.Width = 155;
            _comboKbdTimeout.Items.AddRange(new object[] { "1 Minute(s)", "3 Minute(s)", "5 Minute(s)", "10 Minute(s)", "15 Minute(s)", "30 Minute(s)" });

            rowKbd.Controls.Add(_comboKbdSleepMode);
            rowKbd.Controls.Add(_comboKbdTimeout);
            inputBody.Controls.Add(rowKbd);
            root.Controls.Add(cardInput);

            // 5. AI Studio Camera & Audio Noise-Canceling
            var cardCamAudio = CreateSectionCard(
                "AI Studio Camera & Audio (Noise-Canceling)",
                "Kontrol langsung efek AI Studio Camera (Lighting / Blur / Motion Tracking) & audio laptop.",
                out var camBody);

            var rowCam = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
            _comboCameraMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboCameraMode.Width = 250;
            _comboCameraMode.Items.AddRange(new object[]
            {
                "Off (Tanpa Efek)",
                "Lighting Optimization",
                "Background Blurring",
                "Motion Tracking (Auto-Frame)",
            });
            _comboCameraMode.Margin = new Padding(0, 2, 10, 0);
            rowCam.Controls.Add(_comboCameraMode);
            rowCam.Controls.Add(StyleButton(_btnOpenAiCamera, "Buka AI Studio Camera", 200, 34, Color.MediumPurple));
            camBody.Controls.Add(rowCam);

            var lblMic = new Label { Text = "Input Microphone:", AutoSize = true, ForeColor = Color.LightGray, Font = new Font("Segoe UI", 8.5F) };
            camBody.Controls.Add(lblMic);
            _comboMicDevice.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboMicDevice.Width = 460;
            camBody.Controls.Add(_comboMicDevice);

            var lblSpk = new Label { Text = "Output Speaker:", AutoSize = true, ForeColor = Color.LightGray, Font = new Font("Segoe UI", 8.5F), Margin = new Padding(0, 4, 0, 0) };
            camBody.Controls.Add(lblSpk);
            _comboSpkDevice.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboSpkDevice.Width = 460;
            camBody.Controls.Add(_comboSpkDevice);

            var rowMute = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 4) };
            rowMute.Controls.Add(StyleCheck(_chkMicMute, "Mute Mikrofon"));
            _chkSpkMute.Margin = new Padding(16, 3, 0, 3);
            rowMute.Controls.Add(StyleCheck(_chkSpkMute, "Mute Speaker"));
            camBody.Controls.Add(rowMute);

            _lblMyAsusAudio.AutoSize = true;
            _lblMyAsusAudio.MaximumSize = new Size(468, 0);
            _lblMyAsusAudio.Font = new Font("Segoe UI", 8.2F);
            _lblMyAsusAudio.ForeColor = Color.FromArgb(165, 200, 235);
            _lblMyAsusAudio.Margin = new Padding(0, 2, 0, 6);
            camBody.Controls.Add(_lblMyAsusAudio);

            camBody.Controls.Add(StyleButton(_btnOpenMyAsus, "Buka MyASUS (Untuk Realtek AI Noise-Canceling / Gaze)", 460, 32, colorGray));
            root.Controls.Add(cardCamAudio);

            scrollHost.Controls.Add(root);
            Controls.Add(scrollHost);
        }

        private void WireEvents()
        {
            _btnModeAuto.Click += (_, _) => OmniSyncBridge.SetControlMode("auto", true);
            _btnModeManual.Click += (_, _) => OmniSyncBridge.SetControlMode("manual", true);
            _btnOpenOmniChat.Click += (_, _) => OmniSyncBridge.SendActionToOmni("open_omni_chat");

            _btnFanWhisper.Click += (_, _) =>
            {
                Program.modeControl.SetPerformanceMode(AsusACPI.PerformanceSilent);
                OmniSyncBridge.NotifyLocalFanChanged(AsusACPI.PerformanceSilent);
            };
            _btnFanStandard.Click += (_, _) =>
            {
                Program.modeControl.SetPerformanceMode(AsusACPI.PerformanceBalanced);
                OmniSyncBridge.NotifyLocalFanChanged(AsusACPI.PerformanceBalanced);
            };
            _btnFanPerformance.Click += (_, _) =>
            {
                Program.modeControl.SetPerformanceMode(AsusACPI.PerformanceTurbo);
                OmniSyncBridge.NotifyLocalFanChanged(AsusACPI.PerformanceTurbo);
            };

            _chkPixelRefresh.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetOledPixelRefresh(_chkPixelRefresh.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledPixelRefresh = _chkPixelRefresh.Checked });
            };
            _chkTaskbarHide.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetTaskbarAutohide(_chkTaskbarHide.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledTaskbarAutohide = _chkTaskbarHide.Checked });
            };
            _chkTaskbarTrans.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetTaskbarTransparency(_chkTaskbarTrans.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledTaskbarTransparency = _chkTaskbarTrans.Checked });
            };
            _chkTru2Life.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetTru2LifeEnabled(_chkTru2Life.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { Tru2LifeEnabled = _chkTru2Life.Checked });
            };
            _chkTargetMode.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                TargetModeOverlay.SetEnabled(_chkTargetMode.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { TargetModeEnabled = _chkTargetMode.Checked });
            };

            _chkTouchpad.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                bool actual = MyAsusNativeControl.SetTouchpadEnabled(_chkTouchpad.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { TouchpadEnabled = actual });
            };
            _chkFnLock.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetFnLock(_chkFnLock.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { FnLock = _chkFnLock.Checked });
            };

            EventHandler kbdChanged = (_, _) =>
            {
                if (_updatingUi) return;
                string mode = _comboKbdSleepMode.SelectedIndex switch
                {
                    0 => "never",
                    1 => "ac_and_battery",
                    _ => "battery_only",
                };
                int[] minsMap = { 1, 3, 5, 10, 15, 30 };
                int mins = _comboKbdTimeout.SelectedIndex >= 0 && _comboKbdTimeout.SelectedIndex < minsMap.Length
                    ? minsMap[_comboKbdTimeout.SelectedIndex]
                    : 5;
                _comboKbdTimeout.Enabled = mode != "never";
                MyAsusNativeControl.SetKeyboardBacklightSleep(mode, mins);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto
                {
                    KbdBacklightSleepMode = mode,
                    KbdBacklightTimeoutMinutes = mins,
                });
            };
            _comboKbdSleepMode.SelectedIndexChanged += kbdChanged;
            _comboKbdTimeout.SelectedIndexChanged += kbdChanged;

            _comboCameraMode.SelectedIndexChanged += (_, _) =>
            {
                if (_updatingUi) return;
                string mode = _comboCameraMode.SelectedIndex switch
                {
                    1 => "lighting",
                    2 => "blur",
                    3 => "motion_tracking",
                    _ => "off",
                };
                MyAsusNativeControl.SetAiCameraMode(mode);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { AiCameraMode = mode });
            };

            _btnOpenAiCamera.Click += (_, _) =>
            {
                if (!MyAsusNativeControl.LaunchAiStudioCamera())
                {
                    OmniSyncBridge.SendActionToOmni("open_ai_studio_camera");
                }
                Task.Delay(600).ContinueWith(_ => OnBridgeUpdated());
            };

            _chkMicMute.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetMicMuted(_chkMicMute.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { MicMuted = _chkMicMute.Checked });
            };
            _chkSpkMute.CheckedChanged += (_, _) =>
            {
                if (_updatingUi) return;
                MyAsusNativeControl.SetSpeakerMuted(_chkSpkMute.Checked);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { SpeakerMuted = _chkSpkMute.Checked });
            };

            _btnOpenMyAsus.Click += (_, _) => MyAsusNativeControl.OpenMyAsusApp();
        }

        public void RefreshFromCurrentState()
        {
            _updatingUi = true;
            try
            {
                bool isManual = OmniSyncBridge.ControlMode == "manual";
                _btnModeAuto.Activated = !isManual;
                _btnModeManual.Activated = isManual;

                _lblSyncStatus.Text = OmniSyncBridge.OmniConnected
                    ? $"● Tersambung Live 2-Arah ke Omni Assistant · Mode: {(isManual ? "MANUAL" : "OTOMATIS")}"
                    : $"○ Menunggu Omni Assistant (port 38421) · Mode: {(isManual ? "MANUAL" : "OTOMATIS")}";
                _lblSyncStatus.ForeColor = OmniSyncBridge.OmniConnected ? colorEco : Color.Gold;

                int perf = Modes.GetCurrentBase();
                _btnFanWhisper.Activated = perf == AsusACPI.PerformanceSilent;
                _btnFanStandard.Activated = perf == AsusACPI.PerformanceBalanced;
                _btnFanPerformance.Activated = perf == AsusACPI.PerformanceTurbo || perf == AsusACPI.PerformanceFullSpeed;

                var snap = MyAsusNativeControl.BuildSnapshot();
                _chkPixelRefresh.Checked = snap.OledPixelRefresh;
                _chkTaskbarHide.Checked = snap.OledTaskbarAutohide;
                _chkTaskbarTrans.Checked = snap.OledTaskbarTransparency;
                _chkTru2Life.Checked = snap.Tru2LifeEnabled;
                _chkTargetMode.Checked = snap.TargetModeEnabled;
                _chkTouchpad.Checked = snap.TouchpadEnabled;
                _chkFnLock.Checked = snap.FnLock;

                _comboKbdSleepMode.SelectedIndex = snap.KbdBacklightSleepMode switch
                {
                    "never" => 0,
                    "ac_and_battery" => 1,
                    _ => 2,
                };
                int[] minsMap = { 1, 3, 5, 10, 15, 30 };
                int bestIdx = 2;
                int bestDiff = int.MaxValue;
                for (int i = 0; i < minsMap.Length; i++)
                {
                    int d = Math.Abs(minsMap[i] - snap.KbdBacklightTimeoutMinutes);
                    if (d < bestDiff) { bestDiff = d; bestIdx = i; }
                }
                _comboKbdTimeout.SelectedIndex = bestIdx;
                _comboKbdTimeout.Enabled = snap.KbdBacklightSleepMode != "never";

                _comboCameraMode.SelectedIndex = snap.AiCameraMode switch
                {
                    "lighting" => 1,
                    "blur" => 2,
                    "motion_tracking" => 3,
                    _ => 0,
                };
                bool camRun = MyAsusNativeControl.IsAiStudioCameraRunning();
                _btnOpenAiCamera.Text = camRun ? "AI Studio Camera ● Aktif" : "Buka AI Studio Camera";
                _btnOpenAiCamera.Activated = camRun;

                _comboMicDevice.Items.Clear();
                foreach (var d in MyAsusNativeControl.ListAudioInputDevices()) _comboMicDevice.Items.Add(d);
                if (!string.IsNullOrEmpty(snap.AudioInputDevice))
                {
                    int idx = _comboMicDevice.Items.IndexOf(snap.AudioInputDevice);
                    if (idx >= 0) _comboMicDevice.SelectedIndex = idx;
                }

                _comboSpkDevice.Items.Clear();
                foreach (var d in MyAsusNativeControl.ListAudioOutputDevices()) _comboSpkDevice.Items.Add(d);
                if (!string.IsNullOrEmpty(snap.AudioOutputDevice))
                {
                    int idx = _comboSpkDevice.Items.IndexOf(snap.AudioOutputDevice);
                    if (idx >= 0) _comboSpkDevice.SelectedIndex = idx;
                }

                _chkMicMute.Checked = snap.MicMuted;
                _chkSpkMute.Checked = snap.SpeakerMuted;

                _lblMyAsusAudio.Text =
                    $"AI Noise-Canceling (MyASUS Realtek APO): Mic = {snap.AiNoiseCancelingMic} · Speaker = {(snap.AiNoiseCancelingSpeaker ? "ON" : "OFF")}";
            }
            finally
            {
                _updatingUi = false;
            }
        }
    }
}
