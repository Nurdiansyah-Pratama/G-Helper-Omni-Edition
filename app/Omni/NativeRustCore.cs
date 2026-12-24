using System.Runtime.InteropServices;

namespace GHelper.Omni
{
    /// <summary>
    /// Zero-GC P/Invoke bridge to `ghelper_native.dll` (Native Rust Core).
    /// Replaces repeated .NET `Process.GetProcesses*` & managed temp scans with sub-millisecond
    /// native Win32 ToolHelp32/K32EmptyWorkingSet calls and idle self-working-set trimming.
    /// Gracefully falls back to managed C# if the DLL is absent.
    /// </summary>
    public static class NativeRustCore
    {
        public const uint FlagAiCamera = 1u << 0;
        public const uint FlagYogurt = 1u << 1;
        public const uint FlagSysInformer = 1u << 2;
        public const uint FlagCrystalDisk = 1u << 3;
        public const uint FlagConcat = 1u << 4;
        public const uint FlagFigCraft = 1u << 5;
        public const uint FlagPcManager = 1u << 6;
        public const uint FlagLiveWallpaper = 1u << 7;

        [StructLayout(LayoutKind.Sequential)]
        public struct GhMemoryInfo
        {
            public int UsedPct;
            public long AvailableMb;
            public long TotalMb;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GhTempStats
        {
            public long TotalBytes;
            public int FileCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GhBoostReport
        {
            public int RamBeforePct;
            public int RamAfterPct;
            public long RamFreedMb;
            public long TempCleanedBytes;
            public int TempFilesDeleted;
            public int TrimmedProcesses;
            public int PcManagerRunning;
        }

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint gh_rust_core_version();

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint gh_scan_tracked_apps();

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int gh_get_memory_info(out GhMemoryInfo info);

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int gh_scan_temp_stats(out GhTempStats stats);

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int gh_run_pc_boost(out GhBoostReport report);

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int gh_trim_self_working_set();

        [DllImport("ghelper_native.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private static extern int gh_focus_process_window([MarshalAs(UnmanagedType.LPUTF8Str)] string procStem);

        private static int _available = -1; // -1 unknown, 0 no, 1 yes

        public static bool IsAvailable
        {
            get
            {
                if (_available >= 0) return _available == 1;
                try
                {
                    uint v = gh_rust_core_version();
                    _available = v > 0 ? 1 : 0;
                    if (_available == 1)
                        Logger.WriteLine($"Rust Hybrid Core active: ghelper_native.dll v{v}");
                }
                catch
                {
                    _available = 0;
                }
                return _available == 1;
            }
        }

        public static bool TryScanTrackedApps(out uint mask)
        {
            mask = 0;
            if (!IsAvailable) return false;
            try { mask = gh_scan_tracked_apps(); return true; }
            catch { return false; }
        }

        public static bool TryGetMemoryInfo(out GhMemoryInfo info)
        {
            info = default;
            if (!IsAvailable) return false;
            try { return gh_get_memory_info(out info) != 0; }
            catch { return false; }
        }

        public static bool TryScanTempStats(out GhTempStats stats)
        {
            stats = default;
            if (!IsAvailable) return false;
            try { return gh_scan_temp_stats(out stats) != 0; }
            catch { return false; }
        }

        public static bool TryRunPcBoost(out GhBoostReport report)
        {
            report = default;
            if (!IsAvailable) return false;
            try { return gh_run_pc_boost(out report) != 0; }
            catch { return false; }
        }

        public static bool TryFocusProcessWindow(params string[] stems)
        {
            if (!IsAvailable) return false;
            foreach (var s in stems)
            {
                try
                {
                    if (gh_focus_process_window(s) != 0) return true;
                }
                catch { }
            }
            return false;
        }

        public static void TrimIdleMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: false, compacting: true);
                if (IsAvailable)
                {
                    gh_trim_self_working_set();
                }
            }
            catch { }
        }
    }
}
