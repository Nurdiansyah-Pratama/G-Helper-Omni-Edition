using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GHelper.Omni
{
    /// <summary>
    /// Native ultra-lightweight ASUS Target Mode replacement:
    /// Keeps the active foreground window at 100% brightness while dimming all non-active areas
    /// with 4 click-through translucent black strips (no MyASUS dependency, zero focus stealing).
    /// </summary>
    public static class TargetModeOverlay
    {
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT rect, int cbSize);

        private sealed class DimStripForm : Form
        {
            public DimStripForm()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                BackColor = Color.Black;
                Opacity = 0.52;
                Enabled = false;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    return cp;
                }
            }
        }

        private static bool _enabled = false;
        private static DimStripForm[]? _strips;
        private static System.Windows.Forms.Timer? _timer;
        private static Rectangle _lastActiveRect = Rectangle.Empty;

        public static bool IsAsusTargetModeProcessRunning()
        {
            try { return Process.GetProcessesByName("AsusTargetMode").Length > 0; }
            catch { return false; }
        }

        public static bool IsEnabled => _enabled || IsAsusTargetModeProcessRunning();

        public static void SetEnabled(bool enable)
        {
            AppConfig.Set("omni_target_mode", enable ? 1 : 0);

            if (Program.settingsForm != null && Program.settingsForm.IsHandleCreated && Program.settingsForm.InvokeRequired)
            {
                Program.settingsForm.BeginInvoke(() => SetEnabledOnUiThread(enable));
            }
            else
            {
                SetEnabledOnUiThread(enable);
            }
        }

        private static void SetEnabledOnUiThread(bool enable)
        {
            if (!enable)
            {
                _enabled = false;
                StopNativeStrips();
                // Also stop MyASUS AsusTargetMode if user turns Target Mode OFF so screen is truly undimmed
                try
                {
                    foreach (var p in Process.GetProcessesByName("AsusTargetMode"))
                    {
                        try { p.Kill(); } catch { }
                    }
                }
                catch { }
                return;
            }

            // If official AsusTargetMode is already dimming, avoid double-dimming
            if (IsAsusTargetModeProcessRunning())
            {
                _enabled = true;
                StopNativeStrips();
                return;
            }

            _enabled = true;
            if (_strips == null)
            {
                _strips = new[]
                {
                    new DimStripForm(), // Top
                    new DimStripForm(), // Bottom
                    new DimStripForm(), // Left
                    new DimStripForm(), // Right
                };
            }
            if (_timer == null)
            {
                _timer = new System.Windows.Forms.Timer { Interval = 65 };
                _timer.Tick += (_, _) => UpdateOverlayRegions();
            }
            _lastActiveRect = Rectangle.Empty;
            _timer.Start();
            UpdateOverlayRegions();
        }

        private static void StopNativeStrips()
        {
            try { _timer?.Stop(); } catch { }
            if (_strips != null)
            {
                foreach (var s in _strips)
                {
                    try { s.Hide(); } catch { }
                }
            }
            _lastActiveRect = Rectangle.Empty;
        }

        private static void UpdateOverlayRegions()
        {
            if (!_enabled || _strips == null) return;
            if (IsAsusTargetModeProcessRunning())
            {
                StopNativeStrips();
                return;
            }

            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || IsIconic(fg))
            {
                HideStrips();
                return;
            }

            // Do not dim if our own strip or desktop shell is foreground
            foreach (var s in _strips)
            {
                if (s.IsHandleCreated && s.Handle == fg) return;
            }

            RECT r;
            if (DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<RECT>()) != 0)
            {
                if (!GetWindowRect(fg, out r))
                {
                    HideStrips();
                    return;
                }
            }

            var active = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (active.Width < 80 || active.Height < 60)
            {
                HideStrips();
                return;
            }

            var screen = Screen.FromRectangle(active).Bounds;
            // Fullscreen window -> hide strips completely
            if (active.Width >= screen.Width - 6 && active.Height >= screen.Height - 6)
            {
                HideStrips();
                return;
            }

            if (active == _lastActiveRect) return;
            _lastActiveRect = active;

            var clamped = Rectangle.Intersect(screen, active);
            if (clamped.IsEmpty)
            {
                HideStrips();
                return;
            }

            // 0: Top strip, 1: Bottom strip, 2: Left strip, 3: Right strip
            var rects = new[]
            {
                new Rectangle(screen.Left, screen.Top, screen.Width, Math.Max(0, clamped.Top - screen.Top)),
                new Rectangle(screen.Left, clamped.Bottom, screen.Width, Math.Max(0, screen.Bottom - clamped.Bottom)),
                new Rectangle(screen.Left, clamped.Top, Math.Max(0, clamped.Left - screen.Left), clamped.Height),
                new Rectangle(clamped.Right, clamped.Top, Math.Max(0, screen.Right - clamped.Right), clamped.Height),
            };

            for (int i = 0; i < 4; i++)
            {
                var strip = _strips[i];
                var rc = rects[i];
                if (rc.Width <= 0 || rc.Height <= 0)
                {
                    if (strip.Visible) strip.Hide();
                }
                else
                {
                    strip.Bounds = rc;
                    if (!strip.Visible) strip.Show();
                }
            }
        }

        private static void HideStrips()
        {
            if (_strips == null) return;
            foreach (var s in _strips)
            {
                if (s.Visible) s.Hide();
            }
            _lastActiveRect = Rectangle.Empty;
        }

        public static void DisposeAll()
        {
            _enabled = false;
            try { _timer?.Stop(); _timer?.Dispose(); } catch { }
            _timer = null;
            if (_strips != null)
            {
                foreach (var s in _strips)
                {
                    try { s.Close(); s.Dispose(); } catch { }
                }
                _strips = null;
            }
        }
    }
}
