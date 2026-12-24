using GHelper.Mode;
using GHelper.UI;
using NAudio.CoreAudioApi;
using System.Drawing.Drawing2D;

namespace GHelper.Omni
{
    /// <summary>
    /// Modern DPI-aware MyASUS Suite & Omni Sync control panel inside G-Helper Omni Edition.
    /// Styled with sleek dark MyASUS accent-stripe cards, pill toggle switches, sticky header,
    /// and smooth Windows 11 vertical scrolling — synced live 2-way with Omni Assistant.
    /// </summary>
    public sealed class MyAsusSuiteForm : RForm
    {
        private readonly float _dpi;
        private bool _updatingUi = false;

        private SmoothScrollPanel _scrollHost = default!;
        private Panel _contentStack = default!;

        // Sticky Header: Control Mode & Live Status
        private readonly Label _lblSyncBadge = new();
        private readonly RButton _btnModeAuto = new();
        private readonly RButton _btnModeManual = new();
        private readonly RButton _btnOpenOmniChat = new();

        // Card 1: Fan Profile
        private readonly RButton _btnFanWhisper = new();
        private readonly RButton _btnFanStandard = new();
        private readonly RButton _btnFanPerformance = new();

        // Card 2: PC Boost & Microsoft PC Manager
        private readonly Label _lblBoostMetrics = new();
        private readonly RButton _btnPcBoost = new();
        private readonly RButton _btnOpenPcManager = new();
        private readonly Label _lblBoostStatus = new();

        // Card 3: Custom Apps & System Tools
        private readonly RButton _btnToolConcat = new();
        private readonly RButton _btnToolFigCraft = new();
        private readonly RButton _btnToolLiveWallpaper = new();
        private readonly RButton _btnToolYogurt = new();
        private readonly RButton _btnToolSysInformer = new();
        private readonly RButton _btnToolCrystalDisk = new();
        private readonly RButton _btnToolYazi = new();
        private readonly RButton _btnToolBottom = new();
        private readonly RButton _btnToolRclone = new();
        private readonly Label _lblToolsInfo = new();

        // Card 2: OLED Care
        private readonly RButton _btnPixelRefresh = new();
        private readonly RButton _btnTaskbarHide = new();
        private readonly RButton _btnTaskbarTrans = new();

        // Card 3: Display Enhancement
        private readonly RButton _btnTru2Life = new();
        private readonly RButton _btnTargetMode = new();

        // Card 4: Input & Keyboard Sleep
        private readonly RButton _btnTouchpad = new();
        private readonly RButton _btnFnLock = new();
        private readonly RButton _btnKbdNever = new();
        private readonly RButton _btnKbdAll = new();
        private readonly RButton _btnKbdBat = new();
        private readonly RComboBox _comboKbdTimeout = new();

        // Card 5: AI Studio Camera
        private readonly RButton _btnOpenAiCamera = new();
        private readonly RButton _btnCamOff = new();
        private readonly RButton _btnCamLight = new();
        private readonly RButton _btnCamBlur = new();
        private readonly RButton _btnCamMotion = new();

        // Card 6: Audio & Noise-Canceling
        private readonly RComboBox _comboMicDevice = new();
        private readonly RComboBox _comboSpkDevice = new();
        private readonly RButton _btnMicMute = new();
        private readonly RButton _btnSpkMute = new();
        private readonly Label _lblMyAsusAudio = new();
        private readonly RButton _btnOpenMyAsus = new();

        private static readonly Color CardBg = Color.FromArgb(36, 36, 36);
        private static readonly Color CardBorder = Color.FromArgb(56, 56, 56);
        private static readonly Color HeaderBg = Color.FromArgb(24, 24, 24);
        private static readonly Color MutedText = Color.FromArgb(165, 165, 165);
        private static readonly Color AccentBlue = Color.FromArgb(58, 174, 239);
        private static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentIndigo = Color.FromArgb(115, 125, 255);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentPurple = Color.FromArgb(168, 85, 247);
        private static readonly Color AccentCyan = Color.FromArgb(34, 211, 238);

        public MyAsusSuiteForm()
        {
            _dpi = Math.Max(1.0f, DeviceDpi / 96f);

            Text = "MyASUS Suite — G-Helper Omni Edition";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            ShowIcon = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;

            var screen = Screen.PrimaryScreen ?? Screen.FromControl(this);
            int targetW = Math.Min(S(680), (int)(screen.WorkingArea.Width * 0.88));
            int targetH = Math.Min(S(660), (int)(screen.WorkingArea.Height * 0.82));
            ClientSize = new Size(targetW, targetH);

            BuildLayout();
            InitTheme(false);
            ApplyCustomDarkPolish();
            WireEvents();
            RefreshFromCurrentState();

            OmniSyncBridge.StateUpdated += OnBridgeUpdated;
            Activated += (_, _) => OmniSyncBridge.RefreshAiCameraStatusNow();
            FormClosed += (_, _) =>
            {
                OmniSyncBridge.StateUpdated -= OnBridgeUpdated;
                Task.Delay(600).ContinueWith(_ =>
                {
                    if (!(Program.settingsForm?.Visible ?? false))
                        NativeRustCore.TrimIdleMemory();
                });
            };
        }

        private int S(int px96) => (int)Math.Round(px96 * _dpi);

        private void OnBridgeUpdated()
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(RefreshFromCurrentState);
        }

        /* ======================== Layout Builder ======================== */

        private void BuildLayout()
        {
            SuspendLayout();
            BackColor = Color.FromArgb(26, 26, 26);

            // 1. Sticky Top Header Bar
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(104),
                BackColor = HeaderBg,
                Padding = new Padding(S(18), S(12), S(18), S(12)),
            };
            header.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(52, 52, 52), 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var topRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(36),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));

            var lblHeadTitle = new Label
            {
                Text = "MyASUS Suite & Omni Sync",
                UseMnemonic = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 11.5F, FontStyle.Bold),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
            };

            _lblSyncBadge.UseMnemonic = false;
            _lblSyncBadge.Dock = DockStyle.Fill;
            _lblSyncBadge.Font = new Font("Segoe UI Semibold", 8.8F);
            _lblSyncBadge.TextAlign = ContentAlignment.MiddleRight;

            topRow.Controls.Add(lblHeadTitle, 0, 0);
            topRow.Controls.Add(_lblSyncBadge, 1, 0);

            var modeGrid = MakeEqualGrid(3, S(38), topMargin: S(6));
            ConfigureButton(_btnModeAuto, "Auto (Omni)", AccentGreen);
            ConfigureButton(_btnModeManual, "Manual", AccentAmber);
            ConfigureButton(_btnOpenOmniChat, "Buka Omni Chat", AccentBlue);
            SetRowButtonMargins(_btnModeAuto, _btnModeManual, _btnOpenOmniChat);
            modeGrid.Controls.Add(_btnModeAuto, 0, 0);
            modeGrid.Controls.Add(_btnModeManual, 1, 0);
            modeGrid.Controls.Add(_btnOpenOmniChat, 2, 0);

            header.Controls.Add(modeGrid);
            header.Controls.Add(topRow);

            // 2. Smooth Scrollable Content Viewport
            _scrollHost = new SmoothScrollPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(26, 26, 26),
                Padding = new Padding(S(16), S(12), S(12), S(16)),
                AutoScrollMargin = new Size(0, S(14)),
            };

            _contentStack = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0),
            };

            // Add cards in REVERSE order because DockStyle.Top stacks last-added at the top!
            var cards = new List<Panel>
            {
                BuildFanCard(),
                BuildPcBoostCard(),
                BuildSystemToolsCard(),
                BuildOledCareCard(),
                BuildDisplayEnhanceCard(),
                BuildInputKeyboardCard(),
                BuildCameraCard(),
                BuildAudioCard(),
            };

            for (int i = cards.Count - 1; i >= 0; i--)
            {
                _contentStack.Controls.Add(cards[i]);
            }

            _scrollHost.Controls.Add(_contentStack);

            Controls.Add(_scrollHost);
            Controls.Add(header);

            ResumeLayout(true);
        }

        private Panel BuildFanCard()
        {
            var card = CreateAccentCard(
                "Fan Profile",
                "Pilih profil kecepatan kipas pendingin (ATKACPI native, sinkron 2-arah ke G-Helper & Omni).",
                AccentBlue,
                out var body);

            var grid = MakeEqualGrid(3, S(42), topMargin: S(4));
            ConfigureButton(_btnFanWhisper, "Whisper / Silent", AccentGreen);
            ConfigureButton(_btnFanStandard, "Standard / Balanced", AccentBlue);
            ConfigureButton(_btnFanPerformance, "Performance / Turbo", colorTurbo);
            SetRowButtonMargins(_btnFanWhisper, _btnFanStandard, _btnFanPerformance);
            grid.Controls.Add(_btnFanWhisper, 0, 0);
            grid.Controls.Add(_btnFanStandard, 1, 0);
            grid.Controls.Add(_btnFanPerformance, 2, 0);

            AddDockedTop(body, grid);
            return card;
        }

        private Panel BuildPcBoostCard()
        {
            var card = CreateAccentCard(
                "PC Boost & Microsoft PC Manager",
                "Bersihkan RAM working-set & file %TEMP% aman ala tombol Boost PC Manager (tersinkron live ke Omni).",
                AccentGreen,
                out var body);

            _lblBoostMetrics.UseMnemonic = false;
            _lblBoostMetrics.AutoSize = true;
            _lblBoostMetrics.Dock = DockStyle.Top;
            _lblBoostMetrics.Font = new Font("Segoe UI Semibold", 8.8F);
            _lblBoostMetrics.ForeColor = Color.FromArgb(145, 225, 195);
            _lblBoostMetrics.Padding = new Padding(0, 0, 0, S(6));
            AddDockedTop(body, _lblBoostMetrics);

            var grid = MakeEqualGrid(2, S(42), topMargin: S(2));
            ConfigureButton(_btnPcBoost, "Boost PC Sekarang (RAM + Temp)", AccentGreen);
            ConfigureButton(_btnOpenPcManager, "Buka Microsoft PC Manager", AccentBlue);
            SetRowButtonMargins(_btnPcBoost, _btnOpenPcManager);
            grid.Controls.Add(_btnPcBoost, 0, 0);
            grid.Controls.Add(_btnOpenPcManager, 1, 0);
            AddDockedTop(body, grid);

            _lblBoostStatus.UseMnemonic = false;
            _lblBoostStatus.AutoSize = true;
            _lblBoostStatus.Dock = DockStyle.Top;
            _lblBoostStatus.Font = new Font("Segoe UI", 8.3F);
            _lblBoostStatus.ForeColor = MutedText;
            _lblBoostStatus.Padding = new Padding(0, S(6), 0, 0);
            AddDockedTop(body, _lblBoostStatus);

            return card;
        }

        private Panel BuildSystemToolsCard()
        {
            var card = CreateAccentCard(
                "Custom Apps & System Tools (AI Operator)",
                "Concat (Video MCP), FigCraft (UI MCP), Live Wallpaper, Yogurt, SysInformer, CrystalDisk, Yazi, btm & rclone — kontrol via Omni Chat.",
                Color.FromArgb(244, 114, 182),
                out var body);

            var row0 = MakeEqualGrid(3, S(42), topMargin: S(2));
            ConfigureButton(_btnToolConcat, "Concat Video (MCP)", Color.FromArgb(244, 63, 94));
            ConfigureButton(_btnToolFigCraft, "FigCraft UI (MCP)", AccentPurple);
            ConfigureButton(_btnToolLiveWallpaper, "Live Wallpaper", Color.FromArgb(99, 102, 241));
            SetRowButtonMargins(_btnToolConcat, _btnToolFigCraft, _btnToolLiveWallpaper);
            row0.Controls.Add(_btnToolConcat, 0, 0);
            row0.Controls.Add(_btnToolFigCraft, 1, 0);
            row0.Controls.Add(_btnToolLiveWallpaper, 2, 0);
            AddDockedTop(body, row0);

            var row1 = MakeEqualGrid(3, S(40), topMargin: S(8));
            ConfigureButton(_btnToolYogurt, "Yogurt Custom", Color.FromArgb(244, 114, 182));
            ConfigureButton(_btnToolSysInformer, "System Informer", AccentBlue);
            ConfigureButton(_btnToolCrystalDisk, "CrystalDiskInfo (SMART)", AccentCyan);
            SetRowButtonMargins(_btnToolYogurt, _btnToolSysInformer, _btnToolCrystalDisk);
            row1.Controls.Add(_btnToolYogurt, 0, 0);
            row1.Controls.Add(_btnToolSysInformer, 1, 0);
            row1.Controls.Add(_btnToolCrystalDisk, 2, 0);
            AddDockedTop(body, row1);

            var row2 = MakeEqualGrid(3, S(40), topMargin: S(8));
            ConfigureButton(_btnToolYazi, "Yazi File Manager", Color.FromArgb(250, 204, 21));
            ConfigureButton(_btnToolBottom, "bottom (btm)", AccentGreen);
            ConfigureButton(_btnToolRclone, "rclone CLI", AccentAmber);
            SetRowButtonMargins(_btnToolYazi, _btnToolBottom, _btnToolRclone);
            row2.Controls.Add(_btnToolYazi, 0, 0);
            row2.Controls.Add(_btnToolBottom, 1, 0);
            row2.Controls.Add(_btnToolRclone, 2, 0);
            AddDockedTop(body, row2);

            _lblToolsInfo.UseMnemonic = false;
            _lblToolsInfo.AutoSize = true;
            _lblToolsInfo.Dock = DockStyle.Top;
            _lblToolsInfo.Font = new Font("Segoe UI", 8.2F);
            _lblToolsInfo.ForeColor = MutedText;
            _lblToolsInfo.Padding = new Padding(0, S(6), 0, 0);
            AddDockedTop(body, _lblToolsInfo);

            return card;
        }

        private Panel BuildOledCareCard()
        {
            var card = CreateAccentCard(
                "ASUS OLED Care",
                "Perlindungan layar OLED untuk mencegah burn-in dan menjaga kualitas panel jangka panjang.",
                AccentGreen,
                out var body,
                headerBadgeText: "Pixel Shift: Permanen ON",
                headerBadgeColor: AccentGreen);

            AddDockedTop(body, CreateToggleRow(
                "Pixel Refresh",
                "Jalankan screen saver OLED khusus setelah idle 30 menit.",
                _btnPixelRefresh, AccentBlue));

            AddDockedTop(body, CreateDivider());

            AddDockedTop(body, CreateToggleRow(
                "Auto-hide Windows Taskbar",
                "Sembunyikan taskbar otomatis di mode desktop untuk hindari gambar statis.",
                _btnTaskbarHide, AccentBlue));

            AddDockedTop(body, CreateDivider());

            AddDockedTop(body, CreateToggleRow(
                "Taskbar Transparency Effect",
                "Aktifkan efek semi-transparan pada taskbar Windows.",
                _btnTaskbarTrans, AccentBlue));

            return card;
        }

        private Panel BuildDisplayEnhanceCard()
        {
            var card = CreateAccentCard(
                "Visual Enhancement & Focus",
                "Optimasi video Intel IGCL (Tru2Life) dan peredupan jendela non-aktif (Target Mode).",
                AccentIndigo,
                out var body);

            AddDockedTop(body, CreateToggleRow(
                "Tru2Life Video Enhancement",
                "Optimalkan ketajaman dan kontras video secara native lewat Intel IGCL.",
                _btnTru2Life, AccentIndigo));

            AddDockedTop(body, CreateDivider());

            AddDockedTop(body, CreateToggleRow(
                "Target Mode",
                "Pertahankan kecerahan jendela aktif sambil meredupkan area sekitar.",
                _btnTargetMode, AccentPurple));

            return card;
        }

        private Panel BuildInputKeyboardCard()
        {
            var card = CreateAccentCard(
                "Input Device & Keyboard Backlight Sleep",
                "Kunci/buka touchpad, atur perilaku tombol Fn, dan jadwal tidur lampu keyboard.",
                AccentAmber,
                out var body);

            AddDockedTop(body, CreateToggleRow(
                "Touchpad",
                "Kunci untuk menonaktifkan input touchpad saat mengetik atau pakai mouse.",
                _btnTouchpad, AccentGreen));

            AddDockedTop(body, CreateDivider());

            AddDockedTop(body, CreateToggleRow(
                "Function Key (F1–F12)",
                "Locked Fn = jalankan hotkey langsung; Normal Fn = fungsi F1–F12 standar.",
                _btnFnLock, AccentBlue));

            AddDockedTop(body, CreateDivider());

            var subTitle = new Label
            {
                Text = "Keyboard Backlight Sleep Mode",
                UseMnemonic = false,
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9.2F),
                ForeColor = Color.White,
                Padding = new Padding(0, S(6), 0, S(4)),
                Dock = DockStyle.Top,
            };

            var kbdRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(40),
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, S(2), 0, 0),
            };
            kbdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            kbdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));
            kbdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            kbdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

            ConfigureButton(_btnKbdNever, "Selalu Nyala", AccentAmber);
            ConfigureButton(_btnKbdAll, "AC & Baterai", AccentAmber);
            ConfigureButton(_btnKbdBat, "Baterai Saja", AccentAmber);
            _btnKbdNever.Margin = new Padding(0, S(2), S(6), S(2));
            _btnKbdAll.Margin = new Padding(S(2), S(2), S(6), S(2));
            _btnKbdBat.Margin = new Padding(S(2), S(2), S(6), S(2));

            _comboKbdTimeout.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboKbdTimeout.Dock = DockStyle.None;
            _comboKbdTimeout.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _comboKbdTimeout.Font = new Font("Segoe UI", 9.0F);
            _comboKbdTimeout.Margin = new Padding(S(2), 0, 0, 0);
            _comboKbdTimeout.Items.AddRange(new object[]
            {
                "1 Menit", "3 Menit", "5 Menit", "10 Menit", "15 Menit", "30 Menit"
            });

            kbdRow.Controls.Add(_btnKbdNever, 0, 0);
            kbdRow.Controls.Add(_btnKbdAll, 1, 0);
            kbdRow.Controls.Add(_btnKbdBat, 2, 0);
            kbdRow.Controls.Add(_comboKbdTimeout, 3, 0);

            AddDockedTop(body, subTitle);
            AddDockedTop(body, kbdRow);

            return card;
        }

        private Panel BuildCameraCard()
        {
            var card = CreateAccentCard(
                "AI Studio Camera",
                "Pilih preset efek kamera AI (tersinkron ke AI_Studio_Camera.exe) atau buka aplikasinya langsung.",
                AccentPurple,
                out var body);

            var topRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(42),
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, S(2), 0, S(6)),
            };
            for (int i = 0; i < 4; i++) topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            ConfigureButton(_btnCamOff, "Off", AccentPurple);
            ConfigureButton(_btnCamLight, "Lighting", AccentPurple);
            ConfigureButton(_btnCamBlur, "Bg Blur", AccentPurple);
            ConfigureButton(_btnCamMotion, "Motion Track", AccentPurple);
            SetRowButtonMargins(_btnCamOff, _btnCamLight, _btnCamBlur, _btnCamMotion);

            topRow.Controls.Add(_btnCamOff, 0, 0);
            topRow.Controls.Add(_btnCamLight, 1, 0);
            topRow.Controls.Add(_btnCamBlur, 2, 0);
            topRow.Controls.Add(_btnCamMotion, 3, 0);

            var launchWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(48),
                Padding = new Padding(0, S(8), 0, 0),
                BackColor = Color.Transparent,
            };
            ConfigureButton(_btnOpenAiCamera, "Buka AI Studio Camera", AccentPurple);
            _btnOpenAiCamera.Dock = DockStyle.Fill;
            _btnOpenAiCamera.Margin = new Padding(0);
            launchWrap.Controls.Add(_btnOpenAiCamera);

            AddDockedTop(body, topRow);
            AddDockedTop(body, launchWrap);

            return card;
        }

        private Panel BuildAudioCard()
        {
            var card = CreateAccentCard(
                "Audio & AI Noise-Canceling",
                "Perangkat mikrofon & speaker aktif beserta status Realtek AI Noise-Canceling dari MyASUS.",
                AccentCyan,
                out var body);

            AddDockedTop(body, CreateAudioDeviceRow("Input Microphone", _comboMicDevice, _btnMicMute));
            AddDockedTop(body, CreateAudioDeviceRow("Output Speaker", _comboSpkDevice, _btnSpkMute));

            _lblMyAsusAudio.UseMnemonic = false;
            _lblMyAsusAudio.AutoSize = true;
            _lblMyAsusAudio.Dock = DockStyle.Top;
            _lblMyAsusAudio.Font = new Font("Segoe UI", 8.5F);
            _lblMyAsusAudio.ForeColor = Color.FromArgb(145, 205, 235);
            _lblMyAsusAudio.Padding = new Padding(0, S(6), 0, S(8));
            AddDockedTop(body, _lblMyAsusAudio);

            var btnWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(38),
                BackColor = Color.Transparent,
            };
            ConfigureButton(_btnOpenMyAsus, "Buka MyASUS (Atur Realtek AI Noise-Canceling & Gaze)", colorGray);
            _btnOpenMyAsus.Dock = DockStyle.Fill;
            _btnOpenMyAsus.Margin = new Padding(0);
            btnWrap.Controls.Add(_btnOpenMyAsus);
            AddDockedTop(body, btnWrap);

            return card;
        }

        /* ======================== UI Component Helpers ======================== */

        private Panel CreateAccentCard(
            string title,
            string subtitle,
            Color accentColor,
            out Panel bodyContainer,
            string? headerBadgeText = null,
            Color? headerBadgeColor = null)
        {
            var outer = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 0, 0, S(12)),
                BackColor = Color.Transparent,
            };

            var card = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = CardBg,
                Padding = new Padding(S(18), S(14), S(16), S(14)),
            };
            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var borderPen = new Pen(CardBorder, 1);
                e.Graphics.DrawRectangle(borderPen, rect);

                using var accentBrush = new SolidBrush(accentColor);
                e.Graphics.FillRectangle(accentBrush, 0, 0, Math.Max(3, S(4)), card.Height);
            };

            var headPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = string.IsNullOrEmpty(headerBadgeText) ? 1 : 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            if (string.IsNullOrEmpty(headerBadgeText))
            {
                headPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            }
            else
            {
                headPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
                headPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            }

            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold),
                ForeColor = Color.White,
                Margin = new Padding(0, 0, 0, S(2)),
            };
            headPanel.Controls.Add(lblTitle, 0, 0);

            if (!string.IsNullOrEmpty(headerBadgeText))
            {
                var lblBadge = new Label
                {
                    Text = headerBadgeText,
                    UseMnemonic = false,
                    AutoSize = true,
                    Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI Semibold", 8.2F),
                    ForeColor = headerBadgeColor ?? AccentGreen,
                    TextAlign = ContentAlignment.MiddleRight,
                    Margin = new Padding(0),
                };
                headPanel.Controls.Add(lblBadge, 1, 0);
            }

            var lblSub = new Label
            {
                Text = subtitle,
                UseMnemonic = false,
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedText,
                Padding = new Padding(0, S(1), 0, S(10)),
            };

            bodyContainer = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
            };

            // DockStyle.Top order: add bottom-most first, top-most last
            card.Controls.Add(bodyContainer);
            card.Controls.Add(lblSub);
            card.Controls.Add(headPanel);

            outer.Controls.Add(card);
            return outer;
        }

        private static void AddDockedTop(Panel container, Control ctrl)
        {
            ctrl.Dock = DockStyle.Top;
            container.Controls.Add(ctrl);
            // BringToFront puts the newly added DockStyle.Top control BELOW previously added ones!
            ctrl.BringToFront();
        }

        private Panel CreateDivider()
        {
            var p = new Panel
            {
                Height = S(12),
                BackColor = Color.Transparent,
            };
            p.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(56, 56, 56), 1);
                int y = p.Height / 2;
                e.Graphics.DrawLine(pen, 0, y, p.Width, y);
            };
            return p;
        }

        private TableLayoutPanel CreateToggleRow(string title, string desc, RButton toggleBtn, Color activeColor)
        {
            var row = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, S(3), 0, S(3)),
                Margin = new Padding(0),
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 74F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));

            var textWrap = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, S(10), 0),
            };

            var lblT = new Label
            {
                Text = title,
                UseMnemonic = false,
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI Semibold", 9.3F),
                ForeColor = Color.White,
            };
            var lblD = new Label
            {
                Text = desc,
                UseMnemonic = false,
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = MutedText,
                Padding = new Padding(0, S(2), 0, 0),
            };
            textWrap.Controls.Add(lblD);
            textWrap.Controls.Add(lblT);

            var btnWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(S(6), S(4), 0, S(4)),
            };
            ConfigureButton(toggleBtn, "OFF", activeColor);
            toggleBtn.Dock = DockStyle.Top;
            toggleBtn.Height = S(34);
            toggleBtn.Margin = new Padding(0);
            btnWrap.Controls.Add(toggleBtn);

            row.Controls.Add(textWrap, 0, 0);
            row.Controls.Add(btnWrap, 1, 0);
            return row;
        }

        private Panel CreateAudioDeviceRow(string labelText, RComboBox combo, RButton muteBtn)
        {
            var wrap = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, S(3), 0, S(5)),
            };

            var lbl = new Label
            {
                Text = labelText,
                UseMnemonic = false,
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI Semibold", 8.8F),
                ForeColor = Color.FromArgb(220, 220, 220),
                Padding = new Padding(0, 0, 0, S(4)),
            };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = S(38),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Dock = DockStyle.None;
            combo.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            combo.Font = new Font("Segoe UI", 9.0F);
            combo.Margin = new Padding(0, 0, S(8), 0);

            ConfigureButton(muteBtn, "Aktif", colorTurbo);
            muteBtn.Dock = DockStyle.Fill;
            muteBtn.Margin = new Padding(0, S(2), 0, S(2));

            grid.Controls.Add(combo, 0, 0);
            grid.Controls.Add(muteBtn, 1, 0);

            wrap.Controls.Add(grid);
            wrap.Controls.Add(lbl);
            return wrap;
        }

        private TableLayoutPanel MakeEqualGrid(int cols, int rowHeight, int topMargin = 0)
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = rowHeight,
                ColumnCount = cols,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, topMargin, 0, 0),
            };
            float pct = 100F / cols;
            for (int i = 0; i < cols; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            return grid;
        }

        private void ConfigureButton(RButton btn, string text, Color borderColor)
        {
            btn.Text = text;
            btn.UseMnemonic = false;
            btn.Dock = DockStyle.Fill;
            btn.BorderColor = borderColor;
            btn.Font = new Font("Segoe UI Semibold", 8.8F);
            btn.Margin = new Padding(S(4), S(2), S(4), S(2));
            btn.Secondary = true;
            btn.BorderRadius = 5;
        }

        private void SetRowButtonMargins(params RButton[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int left = i == 0 ? 0 : S(4);
                int right = i == buttons.Length - 1 ? 0 : S(4);
                buttons[i].Margin = new Padding(left, S(2), right, S(2));
            }
        }

        private void ApplyCustomDarkPolish()
        {
            BackColor = Color.FromArgb(26, 26, 26);
            _scrollHost.BackColor = Color.FromArgb(26, 26, 26);
            _scrollHost.ApplyScrollbarTheme(darkTheme);
        }

        /* ======================== Events & 2-Way Sync ======================== */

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

            _btnPcBoost.Click += async (_, _) =>
            {
                await OmniSyncBridge.RunBoostAndSyncAsync("ghelper");
            };
            _btnOpenPcManager.Click += (_, _) =>
            {
                if (!MyAsusNativeControl.OpenPcManager())
                {
                    OmniSyncBridge.SendActionToOmni("open_pc_manager");
                }
                Task.Delay(700).ContinueWith(_ => OnBridgeUpdated());
            };

            _btnToolConcat.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchConcat();
                Task.Delay(600).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolFigCraft.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchFigCraft();
                Task.Delay(600).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolLiveWallpaper.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchLiveWallpaper();
                Task.Delay(600).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolYogurt.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchYogurt();
                Task.Delay(600).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolSysInformer.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchSystemInformer();
                Task.Delay(600).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolCrystalDisk.Click += (_, _) =>
            {
                MyAsusNativeControl.LaunchCrystalDiskInfo();
                Task.Delay(800).ContinueWith(_ => OmniSyncBridge.RefreshLiveAppStatusesNow(forceUi: true));
            };
            _btnToolYazi.Click += (_, _) => MyAsusNativeControl.LaunchYazi();
            _btnToolBottom.Click += (_, _) => MyAsusNativeControl.LaunchBottom();
            _btnToolRclone.Click += (_, _) => MyAsusNativeControl.LaunchRcloneTerminal();

            _btnPixelRefresh.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsOledPixelRefreshEnabled();
                MyAsusNativeControl.SetOledPixelRefresh(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledPixelRefresh = next });
                RefreshFromCurrentState();
            };
            _btnTaskbarHide.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsTaskbarAutohide();
                MyAsusNativeControl.SetTaskbarAutohide(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledTaskbarAutohide = next });
                RefreshFromCurrentState();
            };
            _btnTaskbarTrans.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsTaskbarTransparency();
                MyAsusNativeControl.SetTaskbarTransparency(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { OledTaskbarTransparency = next });
                RefreshFromCurrentState();
            };

            _btnTru2Life.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsTru2LifeEnabled();
                MyAsusNativeControl.SetTru2LifeEnabled(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { Tru2LifeEnabled = next });
                RefreshFromCurrentState();
            };
            _btnTargetMode.Click += (_, _) =>
            {
                bool next = !TargetModeOverlay.IsEnabled;
                TargetModeOverlay.SetEnabled(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { TargetModeEnabled = next });
                RefreshFromCurrentState();
            };

            _btnTouchpad.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsTouchpadEnabled();
                bool actual = MyAsusNativeControl.SetTouchpadEnabled(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { TouchpadEnabled = actual });
                RefreshFromCurrentState();
            };
            _btnFnLock.Click += (_, _) =>
            {
                bool next = !MyAsusNativeControl.IsFnLocked();
                MyAsusNativeControl.SetFnLock(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { FnLock = next });
                RefreshFromCurrentState();
            };

            Action<string> setKbdMode = (mode) =>
            {
                int mins = SelectedKbdMinutes();
                MyAsusNativeControl.SetKeyboardBacklightSleep(mode, mins);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto
                {
                    KbdBacklightSleepMode = mode,
                    KbdBacklightTimeoutMinutes = mins,
                });
                RefreshFromCurrentState();
            };
            _btnKbdNever.Click += (_, _) => setKbdMode("never");
            _btnKbdAll.Click += (_, _) => setKbdMode("ac_and_battery");
            _btnKbdBat.Click += (_, _) => setKbdMode("battery_only");
            _comboKbdTimeout.SelectedIndexChanged += (_, _) =>
            {
                if (_updatingUi) return;
                var (curMode, _) = MyAsusNativeControl.GetKeyboardBacklightSleep();
                if (curMode == "never") curMode = "battery_only";
                setKbdMode(curMode);
            };

            Action<string> setCamMode = (mode) =>
            {
                MyAsusNativeControl.SetAiCameraMode(mode);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { AiCameraMode = mode });
                RefreshFromCurrentState();
            };
            _btnCamOff.Click += (_, _) => setCamMode("off");
            _btnCamLight.Click += (_, _) => setCamMode("lighting");
            _btnCamBlur.Click += (_, _) => setCamMode("blur");
            _btnCamMotion.Click += (_, _) => setCamMode("motion_tracking");

            _btnOpenAiCamera.Click += (_, _) =>
            {
                if (!MyAsusNativeControl.LaunchAiStudioCamera())
                {
                    OmniSyncBridge.SendActionToOmni("open_ai_studio_camera");
                }
                Task.Delay(500).ContinueWith(_ => OmniSyncBridge.RefreshAiCameraStatusNow(forcePushToOmni: true));
                Task.Delay(1300).ContinueWith(_ => OmniSyncBridge.RefreshAiCameraStatusNow(forcePushToOmni: false));
            };

            _btnMicMute.Click += (_, _) =>
            {
                bool next = !Helpers.Audio.IsMicMuted();
                MyAsusNativeControl.SetMicMuted(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { MicMuted = next });
                RefreshFromCurrentState();
            };
            _btnSpkMute.Click += (_, _) =>
            {
                bool next = !Helpers.Audio.IsMuted();
                MyAsusNativeControl.SetSpeakerMuted(next);
                OmniSyncBridge.NotifyLocalMyAsusChanged(new MyAsusPatchDto { SpeakerMuted = next });
                RefreshFromCurrentState();
            };

            _btnOpenMyAsus.Click += (_, _) => MyAsusNativeControl.OpenMyAsusApp();
        }

        private int SelectedKbdMinutes()
        {
            int[] map = { 1, 3, 5, 10, 15, 30 };
            int idx = _comboKbdTimeout.SelectedIndex;
            return idx >= 0 && idx < map.Length ? map[idx] : 5;
        }

        public void RefreshFromCurrentState()
        {
            _updatingUi = true;
            try
            {
                bool isManual = OmniSyncBridge.ControlMode == "manual";
                _btnModeAuto.Activated = !isManual;
                _btnModeManual.Activated = isManual;

                _lblSyncBadge.Text = OmniSyncBridge.OmniConnected
                    ? (isManual ? "● Omni Live · Manual" : "● Omni Live · Auto")
                    : (isManual ? "○ Standby · Manual" : "○ Standby · Auto");
                if (NativeRustCore.IsAvailable)
                    _lblSyncBadge.Text += " · Rust";
                _lblSyncBadge.ForeColor = OmniSyncBridge.OmniConnected
                    ? (isManual ? AccentAmber : AccentGreen)
                    : Color.Gray;

                int perf = Modes.GetCurrentBase();
                _btnFanWhisper.Activated = perf == AsusACPI.PerformanceSilent;
                _btnFanStandard.Activated = perf == AsusACPI.PerformanceBalanced;
                _btnFanPerformance.Activated = perf == AsusACPI.PerformanceTurbo || perf == AsusACPI.PerformanceFullSpeed;

                var (ramPct, ramAvailMb) = MyAsusNativeControl.GetMemoryUsage();
                var (tempMb, tempFiles) = MyAsusNativeControl.GetTempJunkStats();
                bool pcmInstalled = MyAsusNativeControl.IsPcManagerInstalled();
                bool pcmRunning = MyAsusNativeControl.IsPcManagerRunning();

                _lblBoostMetrics.Text = $"RAM Terpakai: {ramPct}% ({ramAvailMb} MB bebas)  ·  File Temp: {tempMb:0.0} MB ({tempFiles} item)  ·  PC Manager: {(pcmRunning ? "Aktif" : pcmInstalled ? "Siap" : "Native")}";
                _btnPcBoost.Enabled = !OmniSyncBridge.BoostInProgress;
                _btnPcBoost.Activated = OmniSyncBridge.BoostInProgress;
                _btnPcBoost.Text = OmniSyncBridge.BoostInProgress ? "Sedang Boost RAM & Temp..." : "Boost PC Sekarang (RAM + Temp)";
                _btnOpenPcManager.Activated = pcmRunning;
                _btnOpenPcManager.Text = pcmRunning ? "PC Manager ● Aktif (Buka)" : "Buka Microsoft PC Manager";

                _lblBoostStatus.Text = OmniSyncBridge.LastBoost != null && !string.IsNullOrWhiteSpace(OmniSyncBridge.LastBoost.Message)
                    ? OmniSyncBridge.LastBoost.Message
                    : "Klik Boost untuk membersihkan RAM & file temp aman; status langsung tersinkron ke Omni & PC Manager.";

                bool cctInst = MyAsusNativeControl.FindConcatExe() != null;
                bool cctRun = MyAsusNativeControl.IsConcatRunning();
                _btnToolConcat.Enabled = cctInst;
                _btnToolConcat.Activated = cctRun;
                _btnToolConcat.Text = cctRun ? "Concat ● Aktif (MCP)" : (cctInst ? "Concat Video Editor (MCP)" : "Concat (N/A)");

                bool fgcInst = MyAsusNativeControl.FindFigCraftExe() != null;
                bool fgcRun = MyAsusNativeControl.IsFigCraftRunning();
                _btnToolFigCraft.Enabled = fgcInst;
                _btnToolFigCraft.Activated = fgcRun;
                _btnToolFigCraft.Text = fgcRun ? "FigCraft ● Aktif (MCP)" : (fgcInst ? "FigCraft UI (MCP)" : "FigCraft (N/A)");

                bool lwInst = MyAsusNativeControl.FindLiveWallpaperUiExe() != null || MyAsusNativeControl.FindLiveWallpaperDaemonExe() != null;
                bool lwRun = MyAsusNativeControl.IsLiveWallpaperRunning();
                _btnToolLiveWallpaper.Enabled = lwInst;
                _btnToolLiveWallpaper.Activated = lwRun;
                _btnToolLiveWallpaper.Text = lwRun ? "Wallpaper ● Aktif" : (lwInst ? "Live Wallpaper" : "Wallpaper (N/A)");

                bool yogInst = MyAsusNativeControl.FindYogurtExe() != null;
                bool yogRun = MyAsusNativeControl.IsYogurtRunning();
                _btnToolYogurt.Enabled = yogInst;
                _btnToolYogurt.Activated = yogRun;
                _btnToolYogurt.Text = yogRun ? "Yogurt ● Aktif" : (yogInst ? "Yogurt Custom" : "Yogurt (N/A)");

                bool sysInst = MyAsusNativeControl.FindSystemInformerExe() != null;
                bool sysRun = MyAsusNativeControl.IsSystemInformerRunning();
                _btnToolSysInformer.Enabled = sysInst;
                _btnToolSysInformer.Activated = sysRun;
                _btnToolSysInformer.Text = sysRun ? "Sys Informer ● Aktif" : (sysInst ? "System Informer" : "Sys Informer (N/A)");

                bool cdiInst = MyAsusNativeControl.FindCrystalDiskInfoExe() != null;
                bool cdiRun = MyAsusNativeControl.IsCrystalDiskInfoRunning();
                _btnToolCrystalDisk.Enabled = cdiInst;
                _btnToolCrystalDisk.Activated = cdiRun;
                _btnToolCrystalDisk.Text = cdiRun ? "CrystalDisk ● Aktif" : (cdiInst ? "CrystalDiskInfo" : "CrystalDisk (N/A)");

                bool yaziInst = MyAsusNativeControl.FindYaziExe() != null;
                bool btmInst = MyAsusNativeControl.FindBottomExe() != null;
                bool rcInst = MyAsusNativeControl.FindRcloneExe() != null;
                _btnToolYazi.Enabled = yaziInst;
                _btnToolBottom.Enabled = btmInst;
                _btnToolRclone.Enabled = rcInst;

                _lblToolsInfo.Text = $"Terdeteksi: Concat {(cctInst ? "✓" : "✗")} · FigCraft {(fgcInst ? "✓" : "✗")} · Wallpaper {(lwInst ? "✓" : "✗")} · Yogurt {(yogInst ? "✓" : "✗")} · SysInfo {(sysInst ? "✓" : "✗")} · DiskInfo {(cdiInst ? "✓" : "✗")} · Yazi {(yaziInst ? "✓" : "✗")} · btm {(btmInst ? "✓" : "✗")} · rclone {(rcInst ? "✓" : "✗")}";

                var snap = MyAsusNativeControl.BuildSnapshot();

                SetToggleVisual(_btnPixelRefresh, snap.OledPixelRefresh, "ON", "OFF");
                SetToggleVisual(_btnTaskbarHide, snap.OledTaskbarAutohide, "ON", "OFF");
                SetToggleVisual(_btnTaskbarTrans, snap.OledTaskbarTransparency, "ON", "OFF");
                SetToggleVisual(_btnTru2Life, snap.Tru2LifeEnabled, "ON", "OFF");
                SetToggleVisual(_btnTargetMode, snap.TargetModeEnabled, "ON", "OFF");
                SetToggleVisual(_btnTouchpad, snap.TouchpadEnabled, "Unlock", "Locked");
                SetToggleVisual(_btnFnLock, snap.FnLock, "Locked Fn", "Normal Fn");

                _btnKbdNever.Activated = snap.KbdBacklightSleepMode == "never";
                _btnKbdAll.Activated = snap.KbdBacklightSleepMode == "ac_and_battery";
                _btnKbdBat.Activated = snap.KbdBacklightSleepMode != "never" && snap.KbdBacklightSleepMode != "ac_and_battery";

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

                _btnCamOff.Activated = snap.AiCameraMode == "off";
                _btnCamLight.Activated = snap.AiCameraMode == "lighting";
                _btnCamBlur.Activated = snap.AiCameraMode == "blur";
                _btnCamMotion.Activated = snap.AiCameraMode == "motion_tracking";

                bool camRun = MyAsusNativeControl.IsAiStudioCameraRunning();
                _btnOpenAiCamera.Activated = camRun;
                _btnOpenAiCamera.Text = camRun ? "AI Studio Camera ● Sedang Aktif" : "Buka AI Studio Camera";

                PopulateCombo(_comboMicDevice, MyAsusNativeControl.ListAudioInputDevices(), snap.AudioInputDevice);
                PopulateCombo(_comboSpkDevice, MyAsusNativeControl.ListAudioOutputDevices(), snap.AudioOutputDevice);

                SetToggleVisual(_btnMicMute, snap.MicMuted, "Muted", "Aktif");
                SetToggleVisual(_btnSpkMute, snap.SpeakerMuted, "Muted", "Aktif");

                string micModeLabel = snap.AiNoiseCancelingMic switch
                {
                    "off" => "Off",
                    "basic" => "Basic Optimization",
                    "multi_presenter" => "Multi-Presenter",
                    _ => "Single Presenter",
                };
                _lblMyAsusAudio.Text = $"MyASUS Realtek APO  ·  AI Mic: {micModeLabel}  ·  AI Speaker: {(snap.AiNoiseCancelingSpeaker ? "ON" : "OFF")}";
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private static void SetToggleVisual(RButton btn, bool active, string onText, string offText)
        {
            btn.Activated = active;
            btn.Text = active ? onText : offText;
        }

        private static void PopulateCombo(RComboBox combo, List<string> items, string selected)
        {
            bool sameItems = combo.Items.Count == items.Count;
            if (sameItems)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (!string.Equals(combo.Items[i]?.ToString(), items[i], StringComparison.Ordinal))
                    {
                        sameItems = false;
                        break;
                    }
                }
            }

            if (!sameItems)
            {
                combo.Items.Clear();
                foreach (var d in items) combo.Items.Add(d);
            }

            int targetIdx = -1;
            if (!string.IsNullOrEmpty(selected))
            {
                targetIdx = combo.Items.IndexOf(selected);
                if (targetIdx < 0 && combo.Items.Count > 0) targetIdx = 0;
            }
            else if (combo.Items.Count > 0)
            {
                targetIdx = 0;
            }

            if (targetIdx >= 0 && combo.SelectedIndex != targetIdx)
            {
                combo.SelectedIndex = targetIdx;
            }
        }
    }
}
