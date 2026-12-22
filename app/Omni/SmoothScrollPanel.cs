using System.Runtime.InteropServices;

namespace GHelper.Omni
{
    /// <summary>
    /// Flicker-free vertically scrollable container with:
    /// - Windows 11 dark thin scrollbar (`DarkMode_Explorer`)
    /// - Zero auto-jump when clicking buttons (`ScrollToControl` disabled)
    /// - Smooth mouse-wheel scrolling anywhere over child controls (buttons, labels, checkboxes, panels)
    /// </summary>
    public sealed class SmoothScrollPanel : Panel, IMessageFilter
    {
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int SB_HORZ = 0;

        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        private bool _filterAdded = false;

        public SmoothScrollPanel()
        {
            DoubleBuffered = true;
            AutoScroll = true;
            HorizontalScroll.Enabled = false;
            HorizontalScroll.Visible = false;
            HorizontalScroll.Maximum = 0;
            VerticalScroll.SmallChange = 28;
            VerticalScroll.LargeChange = 120;
        }

        public void ApplyScrollbarTheme(bool darkMode)
        {
            if (IsHandleCreated)
            {
                SetWindowTheme(Handle, darkMode ? "DarkMode_Explorer" : "Explorer", null);
                ShowScrollBar(Handle, SB_HORZ, false);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyScrollbarTheme(ControlHelper.DarkMode);
            if (!_filterAdded)
            {
                Application.AddMessageFilter(this);
                _filterAdded = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _filterAdded)
            {
                Application.RemoveMessageFilter(this);
                _filterAdded = false;
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Prevent WinForms from jumping back to top or awkwardly scrolling when clicking buttons inside the scroll area.
        /// </summary>
        protected override Point ScrollToControl(Control activeControl)
        {
            return DisplayRectangle.Location;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (IsHandleCreated)
            {
                HorizontalScroll.Maximum = 0;
                HorizontalScroll.Visible = false;
                ShowScrollBar(Handle, SB_HORZ, false);
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL || IsDisposed || !Visible || !IsHandleCreated)
                return false;

            var form = FindForm();
            if (form == null || !form.Visible)
                return false;

            // Only intercept when mouse cursor is inside this scroll panel
            var screenPt = Cursor.Position;
            var clientPt = PointToClient(screenPt);
            if (!ClientRectangle.Contains(clientPt))
                return false;

            // Let open ComboBox dropdowns handle their own wheel scrolling
            var hovered = GetChildAtPointRecursive(this, clientPt);
            if (hovered is ComboBox cb && cb.DroppedDown)
                return false;

            // Extract wheel delta (high 16 bits of WParam, signed)
            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            if (delta == 0) return false;

            int maxScroll = Math.Max(0, DisplayRectangle.Height - ClientSize.Height);
            if (maxScroll <= 0) return false;

            int currentY = -AutoScrollPosition.Y;
            int step = (int)Math.Round(72 * Math.Max(0.8f, ControlHelper.Scale));
            int nextY = Math.Clamp(currentY - Math.Sign(delta) * step, 0, maxScroll);
            if (nextY != currentY)
            {
                AutoScrollPosition = new Point(0, nextY);
            }
            return true;
        }

        private static Control? GetChildAtPointRecursive(Control parent, Point pt)
        {
            var child = parent.GetChildAtPoint(pt, GetChildAtPointSkip.Invisible);
            if (child == null) return parent;
            return GetChildAtPointRecursive(child, child.PointToClient(parent.PointToScreen(pt)));
        }
    }
}
